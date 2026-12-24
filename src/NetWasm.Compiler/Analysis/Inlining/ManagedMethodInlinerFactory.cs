// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.ArgumentUses;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Analysis.Inlining.Forwarding;
using NetWasm.Compiler.Analysis.Inlining.Initialization;
using NetWasm.Compiler.Analysis.Inlining.ReceiverGroups;
using NetWasm.Compiler.Analysis.Inlining.Requests;

namespace NetWasm.Compiler.Analysis.Inlining;

internal static class ManagedMethodInlinerFactory
{
    public static IManagedMethodInliner Create(
        IManagedInliningResolver resolver,
        ITerminalContinuationInliningPlanner terminalContinuations,
        IJoinedLocalAddressesFactory joinedAddresses)
    {
        var fieldReads = new FieldAddressReadDecider();
        var argumentWrites = new ArgumentWriteDecider();
        var receivers = new ReceiverLocalReader();
        var landings = new InstructionOffsetResolver();
        var branches = new BranchTargetRemapper(landings);
        var entries = new CalleeEntryWriter(new UnassignedLocalFinder(new WholeInitializationDecider()), new LocalZeroingWriter());
        var instructions = new CalleeInstructionRewriter(new CalleeAccessRewriter(), branches);
        return new ManagedMethodInliner(
            resolver,
            new ExposedSlotFinder(fieldReads),
            new InliningRequestReaderFactory(
                joinedAddresses, new ReceiverAddressedLocalFinder(receivers), receivers, new LoopConditionCallDecider(),
                new LocalAddressArgumentFinder()),
            new CallExpander(
                argumentWrites,
                new ConstructedInstancePlacer(new ConstructionDestinationFinder()),
                new ValueReceiverReader(argumentWrites),
                new ForwardedArgumentFinder(argumentWrites, new ArgumentReplacementDecider(fieldReads)),
                terminalContinuations,
                new CalleeWriter(entries, instructions),
                new ContinuedCalleeWriter(entries, instructions)),
            new InlinedBodyBuilder(branches, new ExceptionRegionRemapper(landings)));
    }
}
