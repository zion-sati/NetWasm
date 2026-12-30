// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.FieldAccessors;
using NetWasm.Compiler.Analysis.Inlining.ArgumentUses;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Analysis.Inlining.Forwarding;
using NetWasm.Compiler.Analysis.Inlining.Initialization;
using NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;
using NetWasm.Compiler.Analysis.Inlining.ReceiverGroups;
using NetWasm.Compiler.Analysis.Inlining.Requests;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;

namespace NetWasm.Compiler.Analysis.Inlining;

internal static class ManagedMethodInlinerFactory
{
    public static IManagedMethodInliner Create(
        IManagedInliningResolver resolver,
        ITerminalContinuationInliningPlanner terminalContinuations,
        IJoinedLocalAddressesFactory joinedAddresses,
        IFieldRepository fields,
        IHeldLocalFinder heldLocals)
    {
        var fieldReads = new FieldAddressReadDecider();
        var argumentWrites = new ArgumentWriteDecider();
        var receivers = new ReceiverLocalReader();
        var loopConditions = new LoopConditionCallDecider();
        var landings = new InstructionOffsetResolver();
        var branches = new BranchTargetRemapper(landings);
        var entries = new CalleeEntryWriter(new UnassignedLocalFinder(new WholeInitializationDecider()), new LocalZeroingWriter());
        var instructions = new CalleeInstructionRewriter(new CalleeAccessRewriter(), branches);
        var regions = new ExceptionRegionRemapper(landings);
        var importer = new CalleeRegionImporter(regions);
        return new ManagedMethodInliner(
            resolver,
            new ExposedSlotFinder(fieldReads),
            heldLocals,
            new InliningRequestReaderFactory(
                joinedAddresses, new ReceiverAddressedLocalFinder(receivers, loopConditions), receivers, loopConditions,
                new LocalAddressArgumentFinder()),
            new AccessorCallExpander(new FieldAccessorReader(fields), new LocalLimitCallExpander(
                new CallExpander(
                    argumentWrites,
                    new ConstructedInstancePlacer(new ConstructionDestinationFinder()),
                    new ValueReceiverReader(argumentWrites),
                    new ForwardedArgumentFinder(argumentWrites, new ArgumentReplacementDecider(fieldReads)),
                    terminalContinuations,
                    new CalleeWriter(entries, instructions, importer),
                    new ContinuedCalleeWriter(entries, instructions),
                    new ProtectedCallSiteReader(new HeldValueTypeReader(CilStackTypeResolverFactory.Create(fields))),
                    new ProtectedCalleeWriter(new CalleeWriter(new HoldingCalleeEntryWriter(entries), instructions, importer))))),
            new InlinedBodyBuilder(branches, regions));
    }
}
