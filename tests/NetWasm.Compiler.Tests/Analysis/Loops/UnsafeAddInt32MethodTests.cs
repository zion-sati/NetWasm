// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// Unsafe.Add<T>(ref T, int) among Unsafe.Add's overloads, instantiated for the element type.
public sealed class UnsafeAddInt32MethodTests
{
    private static readonly CliTypeIdentity Element = CliTypeIdentity.GenericParameter(method: true, 0);

    public static TheoryData<string, bool> Overloads() => new()
    {
        { "Add<T>(ref T, int)", true },
        { "Add(ref T, int)", false },
        { "Add<T>(ref T, nint)", false },
        { "Add<T>(void*, int)", false },
        { "Add<T>(ref T)", false },
    };

    [Theory]
    [MemberData(nameof(Overloads))]
    public void MatchesOnlyTheReferenceAndInt32Overload(string overload, bool matches)
    {
        var offset = overload.Contains("nint", StringComparison.Ordinal)
            ? CliTypeIdentity.FromStackKind(CliValueKind.NativeInt)
            : CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var reference = overload.Contains("void*", StringComparison.Ordinal)
            ? CliTypeIdentity.UnmanagedPointer(CliTypeIdentity.FromStackKind(CliValueKind.Void))
            : CliTypeIdentity.ManagedByReference(Element);
        var parameters = overload.EndsWith("(ref T)", StringComparison.Ordinal) ? [reference] : new[] { reference, offset };
        var method = new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000001), new(ValidationTestData.Assembly, 0x02000001),
            "Add", true, new MethodSignatureModel(CliTypeIdentity.ManagedByReference(Element), [.. parameters]), 0)
        {
            GenericArity = overload.StartsWith("Add<T>", StringComparison.Ordinal) ? 1 : 0,
        };

        Assert.Equal(matches, VectorLoopMethod.UnsafeAddInt32.Matches(method));
    }

    [Fact]
    public void NamesUnsafeAddAndInstantiatesItForTheElement()
    {
        var element = CliTypeIdentity.Primitive("i8", CliValueKind.I8);

        var context = VectorLoopMethod.UnsafeAddInt32.Context(element);

        Assert.Equal(("System.Runtime.CompilerServices.Unsafe", "Add"), (VectorLoopMethod.UnsafeAddInt32.Type, VectorLoopMethod.UnsafeAddInt32.Name));
        Assert.Empty(context.TypeArguments);
        Assert.Equal([element], context.MethodArguments);
    }
}
