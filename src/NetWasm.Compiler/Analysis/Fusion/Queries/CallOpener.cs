// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

internal sealed class CallOpener(
    IReceiverCheckWriter receivers, IManagedMethodInliner inliner, IControlFlowGraphBuilder graphs, ITypedStackValidator stacks) : ICallOpener
{
    private readonly IReceiverCheckWriter _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));
    private readonly IManagedMethodInliner _inliner = inliner ?? throw new ArgumentNullException(nameof(inliner));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    public CilMethodBody? Open(MethodInstanceModel method, CilMethodBody body, ImmutableHashSet<int> calls)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(calls);
        var (direct, moved) = _receivers.Write(body, calls);
        var opened = _inliner.Inline(method, direct, _stacks.Validate(_graphs.Build(direct)).InstructionEntryStacks, planned: moved);
        return ReferenceEquals(opened, direct) ? null : opened;
    }
}
