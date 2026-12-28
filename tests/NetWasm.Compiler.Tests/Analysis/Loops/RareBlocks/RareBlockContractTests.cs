// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Loops.RareBlocks;
using static NetWasm.Compiler.Tests.Analysis.Loops.RareBlocks.RareBlockKit;

namespace NetWasm.Compiler.Tests.Analysis.Loops.RareBlocks;

public sealed class RareBlockContractTests
{
    private static readonly RoslynLoop TheLoop = new(6, 19, 21);

    [Fact]
    public void RejectsMissingInputs()
    {
        var layout = LayoutOf(Loop());
        var tails = new LoopTailReader();
        var skippable = new SkippableLoopInstructionFinder(new LoopExitFinder());
        var finder = new RareBlockFinder(new LocalFieldLoadReader(), new LocalFieldLoadComparer(), skippable, tails);
        var mover = new RareBlockMover();
        var versions = new Untouched();
        var layouts = new MethodBranchLayoutReader(new NonFallthroughEntryFinder());

        Assert.Throws<ArgumentNullException>(() => tails.CanRunAheadOf(null!, TheLoop, 15, []));
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, [], TheLoop));
        Assert.Throws<ArgumentNullException>(() => finder.Find(layout, null!, TheLoop));
        Assert.Throws<ArgumentNullException>(() => mover.Move(null!, layout, []));
        Assert.Throws<ArgumentNullException>(() => mover.Move(Loop(), null!, []));
        Assert.Throws<ArgumentNullException>(() => mover.Move(Loop(), layout, null!));
        Assert.Throws<ArgumentNullException>(() => { _ = new RareBlockFinder(null!, new LocalFieldLoadComparer(), skippable, tails); });
        Assert.Throws<ArgumentNullException>(() => { _ = new RareBlockFinder(new LocalFieldLoadReader(), null!, skippable, tails); });
        Assert.Throws<ArgumentNullException>(() => { _ = new RareBlockFinder(new LocalFieldLoadReader(), new LocalFieldLoadComparer(), null!, tails); });
        Assert.Throws<ArgumentNullException>(() => { _ = new RareBlockFinder(new LocalFieldLoadReader(), new LocalFieldLoadComparer(), skippable, null!); });
        Assert.Throws<ArgumentNullException>(() => { _ = new RareBlockOutliner(null!, new RoslynLoopFinder(), finder, mover, new MovedProofCarrier(), versions, true); });
        Assert.Throws<ArgumentNullException>(() => { _ = new RareBlockOutliner(layouts, null!, finder, mover, new MovedProofCarrier(), versions, true); });
        Assert.Throws<ArgumentNullException>(() => { _ = new RareBlockOutliner(layouts, new RoslynLoopFinder(), null!, mover, new MovedProofCarrier(), versions, true); });
        Assert.Throws<ArgumentNullException>(() => { _ = new RareBlockOutliner(layouts, new RoslynLoopFinder(), finder, null!, new MovedProofCarrier(), versions, true); });
        Assert.Throws<ArgumentNullException>(() => { _ = new RareBlockOutliner(layouts, new RoslynLoopFinder(), finder, mover, null!, versions, true); });
        Assert.Throws<ArgumentNullException>(() => { _ = new RareBlockOutliner(layouts, new RoslynLoopFinder(), finder, mover, new MovedProofCarrier(), null!, true); });
    }

    private sealed class Untouched : ILoopInvariantSlotVersioner
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body;
    }
}
