// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static ExceptionGroupShapes;

public sealed class SequenceRegionReaderTests
{
    private readonly ISequenceRegionReader _reader = Assert.IsAssignableFrom<ISequenceRegionReader>(new SequenceRegionReader());

    private static StructuredSequence Body() => new([]);

    [Fact]
    public void ASequenceWithNoRegionsHasNoWork()
    {
        Assert.Empty(_reader.Read(StructuredSequence.Empty));
    }

    [Fact]
    public void AnExceptionRegionIsItsGroupAndPlainCodeIsNothing()
    {
        var group = new StructuredExceptionGroupId(4);
        var sequence = new StructuredSequence([new StructuredCode(Occurrence()), new StructuredExceptionRegion(group, null)]);

        Assert.Equal([ExceptionGroupWork.OfGroup(group)], _reader.Read(sequence));
    }

    [Fact]
    public void AnIfIsItsTwoArmsInOrder()
    {
        var whenTrue = Body();
        var whenFalse = Body();

        var work = _reader.Read(new StructuredSequence([new StructuredIf(Occurrence(), whenTrue, whenFalse)]));

        Assert.Same(whenTrue, work[0].Sequence);
        Assert.Same(whenFalse, work[1].Sequence);
        Assert.Equal(2, work.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALoopIsItsBodyThenItsContinueThenItsExit(bool postTest)
    {
        var body = Body();
        var continueBody = Body();
        var exitBody = Body();
        StructuredRegion loop = postTest
            ? new StructuredPostTestLoop(body, Occurrence(), false, continueBody, exitBody)
            : new StructuredLoop(Occurrence(), true, body, continueBody, exitBody);

        var work = _reader.Read(new StructuredSequence([loop]));

        Assert.Same(body, work[0].Sequence);
        Assert.Same(continueBody, work[1].Sequence);
        Assert.Same(exitBody, work[2].Sequence);
        Assert.Equal(3, work.Count);
    }

    [Fact]
    public void ALabeledBlockOrLoopIsItsBody()
    {
        var block = Body();
        var loop = Body();

        var work = _reader.Read(new StructuredSequence(
            [new StructuredLabeledBlock(new StructuredBlockId(0), block), new StructuredLabeledLoop(new StructuredBlockId(0), loop)]));

        Assert.Same(block, work[0].Sequence);
        Assert.Same(loop, work[1].Sequence);
        Assert.Equal(2, work.Count);
    }

    [Fact]
    public void ADispatcherIsItsExitBodiesInOrder()
    {
        var first = Body();
        var second = Body();

        var work = _reader.Read(new StructuredSequence([new StructuredDispatcher(
            null,
            [],
            [new StructuredDispatcherExit(new StructuredBlockId(0), first), new StructuredDispatcherExit(new StructuredBlockId(1), second)])]));

        Assert.Same(first, work[0].Sequence);
        Assert.Same(second, work[1].Sequence);
        Assert.Equal(2, work.Count);
    }

    [Fact]
    public void RegionsComeInReadingOrder()
    {
        var group = new StructuredExceptionGroupId(2);
        var arm = Body();

        var work = _reader.Read(new StructuredSequence(
            [new StructuredExceptionRegion(group, null), new StructuredLabeledBlock(new StructuredBlockId(0), arm)]));

        Assert.Equal(ExceptionGroupWork.OfGroup(group), work[0]);
        Assert.Same(arm, work[1].Sequence);
    }
}
