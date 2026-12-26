// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Core.Tests;

// Each RelaxedSimd overload is one relaxed SIMD instruction, with the opcode the WebAssembly specification gives it.
public sealed class RelaxedSimdInstructionsTests
{
    private static readonly AssemblyIdentity Core = new("NetWasm.CoreLib");

    [Theory]
    [InlineData("SwizzleNative", "i1,i1", 0x100)]
    [InlineData("SwizzleNative", "u1,u1", 0x100)]
    [InlineData("ConvertToInt32Native", "f4", 0x101)]
    [InlineData("ConvertToUInt32Native", "f4", 0x102)]
    [InlineData("ConvertToInt32Native", "f8", 0x103)]
    [InlineData("ConvertToUInt32Native", "f8", 0x104)]
    [InlineData("MultiplyAddEstimate", "f4,f4,f4", 0x105)]
    [InlineData("MultiplyAddNegatedEstimate", "f4,f4,f4", 0x106)]
    [InlineData("MultiplyAddEstimate", "f8,f8,f8", 0x107)]
    [InlineData("MultiplyAddNegatedEstimate", "f8,f8,f8", 0x108)]
    [InlineData("LaneSelectNative", "i1,i1,i1", 0x109)]
    [InlineData("LaneSelectNative", "u1,u1,u1", 0x109)]
    [InlineData("LaneSelectNative", "i2,i2,i2", 0x10a)]
    [InlineData("LaneSelectNative", "u2,u2,u2", 0x10a)]
    [InlineData("LaneSelectNative", "i4,i4,i4", 0x10b)]
    [InlineData("LaneSelectNative", "u4,u4,u4", 0x10b)]
    [InlineData("LaneSelectNative", "i8,i8,i8", 0x10c)]
    [InlineData("LaneSelectNative", "u8,u8,u8", 0x10c)]
    [InlineData("MinNative", "f4,f4", 0x10d)]
    [InlineData("MaxNative", "f4,f4", 0x10e)]
    [InlineData("MinNative", "f8,f8", 0x10f)]
    [InlineData("MaxNative", "f8,f8", 0x110)]
    [InlineData("MultiplyRoundedQ15Native", "i2,i2", 0x111)]
    [InlineData("DotProductNative", "i1,u1", 0x112)]
    [InlineData("DotProductAddNative", "i1,u1,i4", 0x113)]
    public void EachOverloadIsItsInstruction(string name, string lanes, uint opcode)
    {
        Assert.True(RelaxedSimdInstructions.TryGet(Method(name, isStatic: true, arity: 0, Vectors(lanes)), out var instruction));

        Assert.Equal(opcode, instruction.Opcode);
        Assert.Contains(".relaxed_", instruction.Name, StringComparison.Ordinal);
    }

    [Fact]
    public void AnyOtherShapeIsNoOverload()
    {
        Assert.False(RelaxedSimdInstructions.TryGet(Method("MinNative", isStatic: true, arity: 0, Vectors("i4,i4")), out _));
        Assert.False(RelaxedSimdInstructions.TryGet(Method("MinNative", isStatic: false, arity: 0, Vectors("f4,f4")), out _));
        Assert.False(RelaxedSimdInstructions.TryGet(Method("MinNative", isStatic: true, arity: 1, Vectors("f4,f4")), out _));
        Assert.False(RelaxedSimdInstructions.TryGet(Method("get_IsSupported", isStatic: true, arity: 0, []), out _));
    }

    private static CliTypeIdentity[] Vectors(string lanes) => [.. lanes.Split(',').Select(lane => CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Core, "System.Runtime.Intrinsics", "Vector128`1", isValueType: true),
        [CliTypeIdentity.Primitive(lane, CliValueKind.I4)]))];

    private static MethodDefinitionModel Method(string name, bool isStatic, int arity, CliTypeIdentity[] parameters) =>
        new(new(Core, 0x06000001), new(Core, 0x02000001), name, isStatic,
            MethodSignatureModel.Create(CliTypeIdentity.Primitive("i4", CliValueKind.I4), parameters), 1)
        {
            GenericArity = arity,
        };
}
