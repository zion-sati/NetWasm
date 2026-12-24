// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Correctness;

namespace NetWasm.Compiler.Tests;

// PureMathCallClassifier names the Math and MathF functions of floating values that cannot throw, and the C library functions
// they call. Each public floating-only function of CoreLib's Math and MathF, and each floating-only function of its
// RuntimeImports, is either one of them or reviewed here as one that can throw, so a function CoreLib adds fails this
// test until it is reviewed, and each name the lists hold is a function CoreLib has. Only CoreLib's types count.
public sealed class PureMathCallClassifierTests
{
    private static readonly PureMathCallClassifier Classifier = new();

    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly AssemblyIdentity Program = new("fixture");

    // Reviewed as able to throw: Math.Clamp of floating values throws ArgumentException when min > max.
    private static readonly string[] Throwing = ["Clamp"];

    [Fact]
    public void EveryFloatingMathFunctionIsReviewed()
    {
        var functions = FloatingFunctions();
        var admitted = functions.Where(static function => Classifier.IsPure(Model(function))).ToArray();

        Assert.Equal(Throwing, functions.Except(admitted).Select(static function => function.Name).Distinct().Order());
        Assert.Equal(PureMathCallClassifier.Names.Order(), admitted.Select(static function => function.Name).Distinct().Order());
    }

    [Fact]
    public void EveryFloatingLibraryFunctionIsReviewed()
    {
        var functions = FloatingFunctions("System.Runtime", "RuntimeImports", publicOnly: false);
        var admitted = functions.Where(static function => Classifier.IsPure(Model(function))).ToArray();

        Assert.Empty(functions.Except(admitted).Select(static function => function.Name).Distinct());
        Assert.Equal(PureMathCallClassifier.LibraryNames.Order(), admitted.Select(static function => function.Name).Distinct().Order());
    }

    [Theory]
    [InlineData("System", "Math", "Sqrt", true, true)]
    [InlineData("System", "MathF", "Sin", true, true)]
    [InlineData("System", "Math", "Clamp", true, false)]
    [InlineData("System", "Math", "Sqrt", false, false)]
    [InlineData("System", "Numerics", "Sqrt", true, false)]
    [InlineData("System.Runtime", "RuntimeImports", "exp", true, true)]
    [InlineData("System.Runtime", "RuntimeImports", "Exp", true, false)]
    [InlineData("System.Runtime", "Math", "exp", true, false)]
    public void OnlyNamedStaticMathFunctionsArePure(string ns, string type, string name, bool isStatic, bool pure) =>
        Assert.Equal(pure, Classifier.IsPure(Model(new(ns, type, name, isStatic, CliValueKind.F8, [CliValueKind.F8]))));

    // A program's own System.Math or RuntimeImports is its own, whatever its functions are called.
    [Theory]
    [InlineData("System", "Math", "Sqrt")]
    [InlineData("System.Runtime", "RuntimeImports", "exp")]
    public void AProgramsOwnTypeIsNotCoreLibs(string ns, string type, string name) =>
        Assert.False(Classifier.IsPure(Model(new(ns, type, name, true, CliValueKind.F8, [CliValueKind.F8]), Program)));

    [Fact]
    public void ATypeWithoutAnAssemblyIsNotCoreLibs() =>
        Assert.False(CoreLibrary.Declares(CliTypeIdentity.FromStackKind(CliValueKind.F8)));

    // Round(double, int) takes an integer; a Round returning an integer stands for a named function of any other value.
    [Theory]
    [InlineData(CliValueKind.F8, CliValueKind.I4)]
    [InlineData(CliValueKind.I8, CliValueKind.F8)]
    public void AFunctionOfANonFloatingValueIsNotPure(CliValueKind result, CliValueKind second) =>
        Assert.False(Classifier.IsPure(Model(new("System", "Math", "Round", true, result, [CliValueKind.F8, second]))));

    private sealed record Function(string Namespace, string Type, string Name, bool IsStatic, CliValueKind Return,
        CliValueKind[] Parameters);

    private static MethodInstanceModel Model(Function function) => Model(function, CoreLib);

    private static MethodInstanceModel Model(Function function, AssemblyIdentity assembly)
    {
        var signature = MethodSignatureModel.Create(function.Return, function.Parameters);
        var definition = new MethodDefinitionModel(new(assembly, 0x06000002), new(assembly, 0x02000002), function.Name,
            function.IsStatic, signature, 1);
        return new(definition, CliTypeIdentity.Named(assembly, function.Namespace, function.Type, isValueType: false), [], signature);
    }

    // The public static functions of System.Math and System.MathF whose signature holds only float and double.
    private static Function[] FloatingFunctions() =>
        [.. FloatingFunctions("System", "Math", publicOnly: true), .. FloatingFunctions("System", "MathF", publicOnly: true)];

    // The static functions of a CoreLib type (its public ones, or all) whose signature holds only float and double.
    private static Function[] FloatingFunctions(string ns, string name, bool publicOnly)
    {
        using var stream = File.OpenRead(CompilerCorrectnessEnvironment.Discover().CoreLibPath);
        using var assembly = new PEReader(stream);
        var metadata = assembly.GetMetadataReader();
        return [.. metadata.TypeDefinitions
            .Select(metadata.GetTypeDefinition)
            .Where(type => metadata.GetString(type.Namespace) == ns && metadata.GetString(type.Name) == name)
            .SelectMany(type => type.GetMethods().Select(metadata.GetMethodDefinition)
                .Where(method => (method.Attributes & MethodAttributes.Static) != 0 &&
                    (!publicOnly || (method.Attributes & MethodAttributes.MemberAccessMask) == MethodAttributes.Public))
                .Select(method => Floating(metadata.GetBlobBytes(method.Signature)) is { } kinds
                    ? new Function(ns, name, metadata.GetString(method.Name), true, kinds[0], kinds[1..])
                    : null))
            .OfType<Function>()];
    }

    // A non-generic signature blob whose return and parameter types are each R4 or R8, as kinds (the return first).
    private static CliValueKind[]? Floating(byte[] blob)
    {
        if (blob.Length < 3 || (blob[0] & 0x10) != 0 || blob[1] >= 0x80 || blob.Length != blob[1] + 3) return null;
        var kinds = blob[2..].Select(static type => type switch { 0x0C => CliValueKind.F4, 0x0D => CliValueKind.F8, _ => CliValueKind.Unknown })
            .ToArray();
        return kinds.Contains(CliValueKind.Unknown) ? null : kinds;
    }
}
