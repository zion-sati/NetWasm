// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using static ReadHoistingTestSupport;
using Code = (CilOperation Operation, CilOperand Operand);
using Slot = (bool IsArgument, int Index);

// In a loop, a copy's loads become loads of the slot it copies; its store and every load outside the loop stay.
public sealed class LoopSlotCopyRewriterTests
{
    // br 4; nop; ldloc.0; ldfld; pop...: the loads of local 0 at 0, in the loop, and after it.
    [Theory]
    [InlineData(true, CilOperation.LoadArgument)]
    [InlineData(false, CilOperation.LoadLocal)]
    public void OnlyTheLoopsLoadsReadTheSlot(bool argument, CilOperation load)
    {
        var body = Body([Load(0), Op(CilOperation.Pop), To(CilOperation.Branch, 6), Load(0), ReadCount, Op(CilOperation.Pop),
            Load(0), To(CilOperation.BranchIfTrue, 3), Load(0), Op(CilOperation.Pop), Op(CilOperation.Return)], locals: [Holder, Holder]);

        var rewritten = Rewriter([new(2, 6, 7)], new() { [2] = new() { [0] = (argument, 1) } }).Rewrite(body);

        Assert.Equal([0, 8], Loads(rewritten, CilOperation.LoadLocal, 0));
        Assert.Equal([3, 6], Loads(rewritten, load, 1));
        Assert.Equal(body.Instructions.Length, rewritten.Instructions.Length);
    }

    // The outer loop reads local 0 as 1 and the inner one 1 as 2: the inner loop's load of 0 reads 2.
    [Fact]
    public void AnInnerLoopReadsWhatTheOuterOneLeft()
    {
        var body = Nested();

        var rewritten = Rewriter([new(0, 7, 8), new(1, 5, 6)],
            new() { [0] = new() { [0] = (false, 1) }, [1] = new() { [1] = (false, 2) } }).Rewrite(body);

        Assert.Equal([2], Loads(rewritten, CilOperation.LoadLocal, 2));
    }

    [Fact]
    public void ALoadInAProtectedBlockInsideTheLoopStays()
    {
        var body = Nested() with { ExceptionRegions = [LoopLayouts.Catch(2, 2, 4, 1)] };

        Assert.Same(body.Instructions[2], Rewriter([new(0, 7, 8)], new() { [0] = new() { [0] = (false, 1) } }).Rewrite(body).Instructions[2]);
    }

    // br 7; br 5; ldloc.0; ldfld; pop; ldarg.1; brtrue 2; ldarg.1; brtrue 1; ret.
    private static CilMethodBody Nested() =>
        Body([To(CilOperation.Branch, 7), To(CilOperation.Branch, 5), Load(0), ReadCount, Op(CilOperation.Pop), Arg(1),
            To(CilOperation.BranchIfTrue, 2), Arg(1), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return)], locals: [Holder, Holder, Holder]);

    [Fact]
    public void ABodyWithNothingToGainIsReturnedUnread()
    {
        var reads = Nested();
        Assert.Same(reads, Rewriter([new(0, 7, 8)], []).Rewrite(reads));
        Assert.Same(reads, Rewriter(null, [], enabled: false).Rewrite(reads));
        var straight = Body([Load(0), ReadCount, Op(CilOperation.Return)], locals: [Holder]);
        Assert.Same(straight, Rewriter(null, []).Rewrite(straight));
        var noField = Body([To(CilOperation.Branch, 1), Op(CilOperation.Return)]);
        Assert.Same(noField, Rewriter(null, []).Rewrite(noField));
    }

    [Fact]
    public void MissingArgumentsFail()
    {
        var layouts = new MethodBranchLayoutReader(new NonFallthroughEntryFinder());
        var loops = new Loops([]);
        var addressTaken = new AddressTakenVariableFinder();
        var copies = new Copies([]);

        Assert.Throws<ArgumentNullException>(() => new LoopSlotCopyRewriter(null!, loops, addressTaken, copies, true));
        Assert.Throws<ArgumentNullException>(() => new LoopSlotCopyRewriter(layouts, null!, addressTaken, copies, true));
        Assert.Throws<ArgumentNullException>(() => new LoopSlotCopyRewriter(layouts, loops, null!, copies, true));
        Assert.Throws<ArgumentNullException>(() => new LoopSlotCopyRewriter(layouts, loops, addressTaken, null!, true));
        Assert.Throws<ArgumentNullException>(() => Rewriter([], []).Rewrite(null!));
    }

    // Without loops, looking for them fails.
    private static LoopSlotCopyRewriter Rewriter(RoslynLoop[]? loops, Dictionary<int, Dictionary<int, Slot>> copies, bool enabled = true) =>
        new(new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new Loops(loops), new AddressTakenVariableFinder(), new Copies(copies), enabled);

    private static int[] Loads(CilMethodBody body, CilOperation operation, int slot) =>
        [.. body.Instructions.Where(instruction => instruction.Operation == operation && instruction.Operand == new CilOperand.Index(slot))
            .Select(static instruction => instruction.Offset)];

    private static Code Load(int local) => Local(CilOperation.LoadLocal, local);

    private sealed class Loops(RoslynLoop[]? loops) : IRoslynLoopFinder
    {
        public IReadOnlyList<RoslynLoop> Find(MethodBranchLayout layout) => loops ?? throw new InvalidOperationException("No loop to look for.");
    }

    // Each loop's copies, by its entry jump.
    private sealed class Copies(Dictionary<int, Dictionary<int, Slot>> copies) : ILoopSlotCopyFinder
    {
        public IReadOnlyDictionary<int, Slot> Find(CilMethodBody body, MethodBranchLayout layout, RoslynLoop loop, IReadOnlySet<Slot> exposed) =>
            copies.GetValueOrDefault(loop.Jump, []);
    }
}
