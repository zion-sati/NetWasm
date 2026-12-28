// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Analysis.Loops.CheckedSpans;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

// The loop left behind a rare block's jump stays in the method beside its copy: its method's twin starts over, and has no
// place for what the rare blocks did.
internal static class RareBlockOutlinerFactory
{
    public static RareBlockOutliner Create(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, IRuntimeIntrinsicRegistry intrinsics,
        IVectorLoopMethodResolver methods, ISkippableLoopInstructionFinder skippable, bool enabled)
    {
        var layouts = new MethodBranchLayoutReader(new NonFallthroughEntryFinder());
        var loads = new LocalFieldLoadReader();
        var proofs = new MovedProofCarrier();
        var values = new HeldValueRunner(new StoredLocalValueReader());
        var accesses = new CheckedSpanAccessFinder(intrinsics, new LocalMethodReader(new AddressTakenVariableFinder()),
            new LocalLoadReader(new LocalValueFlow(graphs, values, new HeldValueJoiner()), values));
        return new(layouts, new RoslynLoopFinder(), new RareBlockFinder(loads, new LocalFieldLoadComparer(), skippable, new LoopTailReader()),
            new RareBlockMover(), proofs,
            new LoopInvariantSlotVersioner(graphs, stacks,
                new MovedLoopPlanner(layouts, new JumpEnteredLoopFinder(), loads, accesses, new SpanAddressTestWriter(methods),
                    ArrayLoopVersioner.LoopInstructionBudget),
                InFunctionLoopVersionFallback.Instance, methods, proofs, enabled),
            enabled);
    }
}
