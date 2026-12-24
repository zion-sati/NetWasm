// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

public sealed class WidenInt32MethodTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity I4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    // Vector128 has a WidenLower for each narrow lane type.
    [Theory]
    [InlineData("Vector128<int>", true)]
    [InlineData("Vector128<short>", false)]
    [InlineData("int", false)]
    [InlineData("two vectors", false)]
    [InlineData("a type of two arguments", false)]
    [InlineData("Vector128<int> of a generic method", false)]
    public void OnlyTheVectorOfIntsMatches(string parameters, bool matches)
    {
        ImmutableArray<CliTypeIdentity> types = parameters switch
        {
            "Vector128<short>" => [Vector(CliTypeIdentity.Primitive("i2", CliValueKind.I4))],
            "int" => [I4],
            "two vectors" => [Vector(I4), Vector(I4)],
            "a type of two arguments" => [Vector(I4, I4)],
            _ => [Vector(I4)],
        };
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "WidenLower", true,
            new MethodSignatureModel(Vector(CliTypeIdentity.Primitive("i8", CliValueKind.I8)), types), 1)
        {
            GenericArity = parameters.EndsWith("generic method", StringComparison.Ordinal) ? 1 : 0,
        };

        Assert.Equal(matches, VectorLoopMethod.WidenInt32("WidenLower").Matches(method));
    }

    [Fact]
    public void NamesTheHalfAndTakesNoArguments()
    {
        var method = VectorLoopMethod.WidenInt32("WidenUpper");

        var context = method.Context(I4);

        Assert.Equal(("System.Runtime.Intrinsics.Vector128", "WidenUpper"), (method.Type, method.Name));
        Assert.Empty(context.TypeArguments);
        Assert.Empty(context.MethodArguments);
    }

    private static CliTypeIdentity Vector(params CliTypeIdentity[] arguments) => CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics", "Vector128`" + arguments.Length, isValueType: true), [.. arguments]);
}
