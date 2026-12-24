// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Correctness;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// SingleTrigonometryCallClassifier names CoreLib's MathF.Sin, Cos and Tan and the C library functions sinf, cosf and
// tanf they call: static, one float in, a float out. Anything else, a program's own MathF included, is none of them.
public sealed class SingleTrigonometryCallClassifierTests
{
    private static readonly SingleTrigonometryCallClassifier Classifier = new();
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);

    [Theory]
    [InlineData("System", "MathF", "Sin", "Sin")]
    [InlineData("System", "MathF", "Cos", "Cos")]
    [InlineData("System", "MathF", "Tan", "Tan")]
    [InlineData("System.Runtime", "RuntimeImports", "sinf", "Sin")]
    [InlineData("System.Runtime", "RuntimeImports", "cosf", "Cos")]
    [InlineData("System.Runtime", "RuntimeImports", "tanf", "Tan")]
    public void EachFunctionIsNamed(string ns, string type, string name, string function) =>
        Assert.Equal(Enum.Parse<SingleTrigonometricFunction>(function), Classifier.Classify(Model(ns, type, name)));

    [Theory]
    [InlineData("System", "MathF", "Asin")]
    [InlineData("System", "MathF", "SinCos")]
    [InlineData("System", "MathF", "sinf")]
    [InlineData("System", "Math", "Sin")]
    [InlineData("System.Runtime", "RuntimeImports", "Sin")]
    [InlineData("System.Runtime", "RuntimeImports", "sin")]
    [InlineData("System.Numerics", "MathF", "Sin")]
    public void OtherFunctionsAreNone(string ns, string type, string name) =>
        Assert.Null(Classifier.Classify(Model(ns, type, name)));

    // Math.Sin's double signature, an instance method and two arguments are not MathF.Sin's shape.
    [Fact]
    public void OnlyAStaticFunctionOfOneFloatCounts()
    {
        Assert.Null(Classifier.Classify(Model("System", "MathF", "Sin", returns: CliValueKind.F8)));
        Assert.Null(Classifier.Classify(Model("System", "MathF", "Sin", parameters: [CliValueKind.F8])));
        Assert.Null(Classifier.Classify(Model("System", "MathF", "Sin", parameters: [CliValueKind.F4, CliValueKind.F4])));
        Assert.Null(Classifier.Classify(Model("System", "MathF", "Sin", isStatic: false)));
    }

    // A program may declare its own System.MathF, whose Sin is whatever it wrote.
    [Fact]
    public void AProgramsOwnMathFIsNotCoreLibs() =>
        Assert.Null(Classifier.Classify(Model("System", "MathF", "Sin", assembly: new AssemblyIdentity("fixture"))));

    [Fact]
    public void ANullMethodThrows() => Assert.Throws<ArgumentNullException>(() => Classifier.Classify(null!));

    // Each function the classifier names is one CoreLib declares with that shape, so a renamed or retyped declaration
    // fails here rather than silently folding nothing.
    [Theory]
    [InlineData("System", "MathF", "Sin")]
    [InlineData("System", "MathF", "Cos")]
    [InlineData("System", "MathF", "Tan")]
    [InlineData("System.Runtime", "RuntimeImports", "sinf")]
    [InlineData("System.Runtime", "RuntimeImports", "cosf")]
    [InlineData("System.Runtime", "RuntimeImports", "tanf")]
    public void CoreLibDeclaresEachFunction(string ns, string type, string name)
    {
        using var stream = File.OpenRead(CompilerCorrectnessEnvironment.Discover().CoreLibPath);
        using var assembly = new PEReader(stream);
        var metadata = assembly.GetMetadataReader();
        var declared = metadata.TypeDefinitions
            .Select(metadata.GetTypeDefinition)
            .Where(definition => metadata.GetString(definition.Namespace) == ns && metadata.GetString(definition.Name) == type)
            .SelectMany(definition => definition.GetMethods().Select(metadata.GetMethodDefinition))
            .Where(method => metadata.GetString(method.Name) == name && (method.Attributes & MethodAttributes.Static) != 0)
            .Select(method => metadata.GetBlobBytes(method.Signature))
            .ToArray();
        // A static, non-generic method returning float32 (0x0C) and taking one float32.
        Assert.Contains(declared, static blob => blob.SequenceEqual(new byte[] { 0x00, 0x01, 0x0C, 0x0C }));
    }

    private static MethodInstanceModel Model(
        string ns, string type, string name, CliValueKind returns = CliValueKind.F4, CliValueKind[]? parameters = null,
        bool isStatic = true, AssemblyIdentity? assembly = null)
    {
        var owner = assembly ?? CoreLib;
        var signature = MethodSignatureModel.Create(returns, parameters ?? [CliValueKind.F4]);
        var definition = new MethodDefinitionModel(new(owner, 0x06000002), new(owner, 0x02000002), name, isStatic, signature, 1);
        return new(definition, CliTypeIdentity.Named(owner, ns, type, isValueType: false), [], signature);
    }
}
