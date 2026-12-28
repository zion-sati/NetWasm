// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

internal static class RareBlockLoopFinderFactory
{
    // Loops that load fields of a struct local: `ldloca; ldfld`.
    public static IRareBlockLoopFinder CreateForStructs(ISkippableLoopInstructionFinder skippable) => Create(skippable, CilOperation.LoadLocalAddress);

    // Loops that load fields of a local's object: `ldloc; ldfld`.
    public static IRareBlockLoopFinder CreateForObjects(ISkippableLoopInstructionFinder skippable) =>
        new UnchangedObjectLoopFinder(Create(skippable, CilOperation.LoadLocal), new AddressTakenVariableFinder());

    private static RareBlockLoopFinder Create(ISkippableLoopInstructionFinder skippable, CilOperation push) =>
        new(new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(),
            new RareBlockFinder(new LocalFieldLoadReader(push), new LocalFieldLoadComparer(), skippable, new LoopTailReader()), push);
}
