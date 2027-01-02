// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmFunctionShapeReaderTests
{
    [Fact]
    public void ReadsTheValueOfEveryConstantAndCallInPlace()
    {
        var code = Code(Const(5), Const64(300), [0x43, 1, 0, 0, 0x80], [0x44, 2, 0, 0, 0, 0, 0, 0, 0x80], Call(1), [0x41, 0x7f]);

        var shape = Read(code, [0, 1]);

        Assert.Equal(
        [
            new(1, 3, 0x41, 5), new(3, 6, 0x42, 300), new(6, 11, 0x43, unchecked((int)0x80000001)),
            new(11, 20, 0x44, unchecked((long)0x8000000000000002)), new(20, 22, 0x10, 1), new(22, 24, 0x41, -1),
        ], shape.Places);
        Assert.Equal([false, false, false, false, true, false], shape.Places.Select(place => place.IsCall));
    }

    [Fact]
    public void ValuesOfAnyLengthLeaveOneSkeleton() =>
        Assert.Equal(Read(Code(Const(1), Call(0), [Drop]), [0, 1, 0]).Skeleton, Read(Code(Const(70000), Call(2), [Drop]), [0, 1, 0]).Skeleton);

    [Fact]
    public void ACalleesTypeStaysInTheSkeleton() =>
        Assert.NotEqual(Read(Code(Call(0)), [0, 1]).Skeleton, Read(Code(Call(1)), [0, 1]).Skeleton);

    [Fact]
    public void AConstantsTypeStaysInTheSkeleton() =>
        Assert.NotEqual(Read(Code(Const(1)), []).Skeleton, Read(Code(Const64(1)), []).Skeleton);

    // What is not a place stays in the skeleton as it is, whatever feature it belongs to: a vector constant, a relaxed
    // vector operation, a try_table, a tail call and a call through a table.
    [Theory]
    [InlineData(new byte[] { 0xfd, 12, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 0x41 })]
    [InlineData(new byte[] { 0xfd, 0x85, 0x02 })]
    [InlineData(new byte[] { 0x1f, 0x40, 1, 0, 0, 0, 0x0b })]
    [InlineData(new byte[] { 0x12, 0 })]
    [InlineData(new byte[] { 0x11, 0, 0 })]
    public void OtherInstructionsAreKeptWhole(byte[] instruction)
    {
        var body = Code(instruction);

        var shape = Read(body, [0]);

        Assert.Empty(shape.Places);
        Assert.Equal(body, shape.Skeleton);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var reader = new WasmFunctionShapeReader();
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, default, []));
        Assert.Throws<ArgumentNullException>(() => reader.Read([], default, null!));
    }

    private static byte[] Code(params byte[][] instructions) => Content(Body([], instructions));

    private static WasmFunctionShape Read(byte[] body, uint[] functionTypes) =>
        new WasmFunctionShapeReader().Read(body, new WasmMergeRange(0, body.Length), functionTypes);
}
