// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

// Composes the kickoff rewriter; its actors share one member resolver, made when one first needs it.
internal static class StateMachineRewriterFactory
{
    public static IStateMachineRewriter Create(
        Func<IRuntimeAsyncMemberResolver> members,
        IFieldRepository fields,
        ICilBodyLayout layout,
        IMetadataStackTypeResolver stackTypes,
        IComparisonOperationDecider<long> comparisons)
    {
        var shared = new Lazy<IRuntimeAsyncMemberResolver>(members);
        Func<IRuntimeAsyncMemberResolver> runtime = () => shared.Value;
        var dropper = new InstructionDropper();
        var kept = new KeptInstructionDecider();
        return new StateMachineRewriter(
            new KickoffAwaitBuilder(runtime, layout),
            new NopFreeBodyBuilder(layout),
            new OperandProducerFinder(),
            new TemporaryLocalFinder(),
            new StateMachineAwaitRewriter(runtime, new AwaitSuspensionReader(), new KnownAwaitableReader(), dropper),
            new StateReadFolder(new StateTestReader(new StateComparisonDecider(comparisons), kept),
                new StateSwitchChainFolder(dropper, kept), dropper, kept),
            new ReplacementLabeler(),
            new OrphanedLeaveRewriter(),
            new ReachableElementFinder(),
            fields,
            layout,
            stackTypes,
            dropper,
            new CilStackDepthReader());
    }
}
