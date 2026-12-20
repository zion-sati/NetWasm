// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class FloatingConstantReaderTests
{
    private static readonly FloatingConstantReader Reader = new();

    // An ldc.r8 pushes its value; an ldc.r4's widens exactly, so 0.1f reads as 0.1f's own value, not 0.1.
    [Fact]
    public void LiteralsReadAsTheirValues()
    {
        Assert.Equal(2.5, Reader.Read(new CilInstruction(0, 1, CilOperation.LoadFloat64, new CilOperand.ConstantF8(2.5)),
            ConstantValueFacts.None));
        var narrow = Reader.Read(new CilInstruction(0, 1, CilOperation.LoadFloat32, new CilOperand.ConstantF4(0.1f)),
            ConstantValueFacts.None);
        Assert.Equal((double)0.1f, narrow);
        Assert.NotEqual(0.1, narrow);
    }

    // A local or argument load reads the floating constant the flow knows it reads on every path, by its bits, so -0.0
    // stays -0.0.
    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadArgument)]
    public void ALoadReadsTheFloatingConstantTheFlowKnows(CilOperation load)
    {
        var read = Reader.Read(new CilInstruction(4, 5, load, new CilOperand.Index(0)),
            Facts(KnownConstant.Floating(-0.0, CliValueKind.F8)));

        Assert.Equal(BitConverter.DoubleToInt64Bits(-0.0), BitConverter.DoubleToInt64Bits(Assert.NotNull(read)));
    }

    // A load the flow knows nothing of, or knows as an int32, a null or a reference, reads no floating constant.
    [Fact]
    public void ALoadOfAnythingElseReadsNothing()
    {
        var load = new CilInstruction(4, 5, CilOperation.LoadLocal, new CilOperand.Index(0));
        Assert.Null(Reader.Read(load, ConstantValueFacts.None));
        foreach (var known in (KnownConstant[])[KnownConstant.Int32(3), KnownConstant.Null, KnownConstant.NonNull,
            KnownConstant.ArrayOfLength(2)])
        {
            Assert.Null(Reader.Read(load, Facts(known)));
        }
    }

    // Other instructions push no floating constant, even where the flow knows one at their offset.
    [Fact]
    public void OtherInstructionsReadNothing()
    {
        var facts = Facts(KnownConstant.Floating(1, CliValueKind.F8));
        Assert.Null(Reader.Read(new CilInstruction(4, 5, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), facts));
        Assert.Null(Reader.Read(new CilInstruction(4, 5, CilOperation.Duplicate, new CilOperand.None()), facts));
        Assert.Null(Reader.Read(new CilInstruction(4, 5, CilOperation.StoreLocal, new CilOperand.Index(0)), facts));
    }

    private static ConstantValueFacts Facts(KnownConstant known) => new(new Dictionary<int, KnownConstant> { [4] = known });
}
