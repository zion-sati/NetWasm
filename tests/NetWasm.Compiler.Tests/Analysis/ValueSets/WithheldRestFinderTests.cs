// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets;

public sealed class WithheldRestFinderTests
{
    [Fact]
    public void AnInstructionThatNeverEndsHasCodeAfterItToLeaveOut() =>
        Assert.Equal([1], Find(waits: true, Op(CilOperation.Pop), Number(5), Op(CilOperation.Return)));

    [Fact]
    public void ABlockThatRunsToItsEndHasNone() => Assert.Empty(Find(waits: false, Op(CilOperation.Pop), Number(5), Op(CilOperation.Return)));

    // Whatever wrote the stop: the cut, or the rewrite of a call whose callee has no return.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnInstructionAStopFollowsHasNone(bool ruledOut) => Assert.Empty(Find(waits: true, Op(CilOperation.Pop), Op(CilOperation.Nop),
        Op(CilOperation.LoadNull), new(0, 1, CilOperation.Throw, new CilOperand.NeverRuns { RuledOut = ruledOut })));

    // Code before the stop, or a throw of the program's own.
    [Fact]
    public void AnInstructionOtherCodeFollowsHasCodeAfterIt()
    {
        Assert.Equal([1], Find(waits: true, With(CilOperation.StoreStaticField, StaticKind), Op(CilOperation.LoadNull),
            new(0, 1, CilOperation.Throw, new CilOperand.NeverRuns())));
        Assert.Equal([1], Find(waits: true, Op(CilOperation.Pop), Op(CilOperation.LoadNull), Op(CilOperation.Throw)));
    }

    [Fact]
    public void TheMethodIsRequired() => Assert.Throws<ArgumentNullException>(() => new WithheldRestFinder().Find(null!));

    // Take calls itself at 1, and the code follows.
    private static IEnumerable<int> Find(bool waits, params CilInstruction[] after)
    {
        var body = Body(Take, [], [Number(3), With(CilOperation.Call, Take), .. after]);
        var method = new ValueFlowMethod(body, Summarizer().Summarize(body), [true]);
        if (waits) method.Waiting[0] = method.Summary.Blocks[0].Parts[0].Ending;
        return new WithheldRestFinder().Find(method).Select(static rest => rest.Offset);
    }
}
