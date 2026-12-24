// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

public sealed class ArrayLoopInstructionsTests
{
    [Theory]
    [InlineData(CilOperation.LoadLocal, 0, true)]
    [InlineData(CilOperation.LoadLocal, 1, false)]
    [InlineData(CilOperation.LoadArgument, 0, false)]
    public void TellsTheCountersLoad(CilOperation operation, int index, bool counter) =>
        Assert.Equal(counter, ArrayLoopInstructions.IsCounter(Local(operation, index), 0));

    [Theory]
    [InlineData(CilOperation.LoadArgument, 0, true)]
    [InlineData(CilOperation.LoadLocal, 1, true)]
    [InlineData(CilOperation.LoadLocal, 0, false)]
    [InlineData(CilOperation.StoreLocal, 1, false)]
    public void TellsAnArrayFromTheCounter(CilOperation operation, int index, bool array) =>
        Assert.Equal(array, ArrayLoopInstructions.IsArray(Local(operation, index), 0));

    [Theory]
    [InlineData(CilOperation.LoadInt32, "i4", true)]
    [InlineData(CilOperation.LoadInt64, "i8", true)]
    [InlineData(CilOperation.LoadFloat32, "f4", true)]
    [InlineData(CilOperation.LoadFloat64, "f8", true)]
    [InlineData(CilOperation.LoadInt64, "i4", false)]
    [InlineData(CilOperation.LoadNull, "i4", false)]
    public void TellsAConstantOfTheElementsStackType(CilOperation operation, string element, bool value)
    {
        var type = element switch { "i8" => I8, "f4" => R4, "f8" => R8, _ => I4 };

        Assert.Equal(value, ArrayLoopInstructions.IsValue(At(0, operation), 0, type));
    }

    [Fact]
    public void TakesALocalOrArgumentAsAValue() =>
        Assert.True(ArrayLoopInstructions.IsValue(Local(CilOperation.LoadLocal, 2), 0, I4));

    [Fact]
    public void TellsThePrimitiveElements()
    {
        Assert.True(ArrayLoopInstructions.IsPrimitive(I4));
        Assert.True(ArrayLoopInstructions.IsPrimitive(R8));
        Assert.True(ArrayLoopInstructions.IsPrimitive(CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt)));
        Assert.True(ArrayLoopInstructions.IsPrimitive(EnumLike));
        Assert.False(ArrayLoopInstructions.IsPrimitive(Reference));
        Assert.False(ArrayLoopInstructions.IsPrimitive(CliTypeIdentity.SzArray(I4)));
        Assert.False(ArrayLoopInstructions.IsPrimitive(CliTypeIdentity.Named(Assembly, "Fixture", "Pair", isValueType: true)));
    }

    [Fact]
    public void CopiesAnInstructionWithoutItsOffset()
    {
        var copy = ArrayLoopInstructions.Copy(Constant(7, offset: 40));

        Assert.Equal(0, copy.Offset);
        Assert.Equal(Shape(Constant(7)), Shape(copy));
    }

    [Fact]
    public void WritesACallOfTheMethod()
    {
        var method = new FakeArrayMethods().Resolve("Fill", I4);

        var call = ArrayLoopInstructions.Call(method);

        Assert.Equal(CilOperation.Call, call.Operation);
        Assert.Same(method, Assert.IsType<CilOperand.MethodInstance>(call.Operand).Value);
    }
}
