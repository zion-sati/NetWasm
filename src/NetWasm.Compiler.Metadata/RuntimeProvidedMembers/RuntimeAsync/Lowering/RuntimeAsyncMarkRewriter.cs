// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncMarkRewriter : IRuntimeAsyncMarkRewriter
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;
    private readonly IRuntimeAsyncHandlerSkipEmitter _skips;
    private readonly IRuntimeAsyncDispatchEmitter _dispatch;

    public RuntimeAsyncMarkRewriter(
        Func<IRuntimeAsyncMemberResolver> members,
        IRuntimeAsyncHandlerSkipEmitter skips,
        IRuntimeAsyncDispatchEmitter dispatch)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
        _skips = skips ?? throw new ArgumentNullException(nameof(skips));
        _dispatch = dispatch ?? throw new ArgumentNullException(nameof(dispatch));
    }

    public ImmutableArray<CilBodyElement> Rewrite(RuntimeAsyncRewriteRequest request, CilBodyElement.Mark mark, int offset)
    {
        var entries = request.Dispatch.Entries;
        var routes = request.Dispatch.Routes;
        var state = request.Locals.State;
        var elements = new List<CilBodyElement>();
        if (entries.LoopAt.TryGetValue(offset, out var entered) && entered.IsProtected)
            elements.AddRange([Mark(entered.Entry), Op(CilOperation.Nop)]);
        if (entries.BodyEntry is { } bodyEntry && offset == request.Body.Instructions[0].Offset)
            elements.AddRange([Mark(bodyEntry), Op(CilOperation.Nop)]);
        elements.Add(mark);
        // Skipped before anything else: the suspension being built is the caller's to drop.
        if (request.Dispatch.Skips.TryGetValue(offset, out var skip))
            elements.AddRange(_skips.Emit(skip, request.Locals.Suspending));
        if (request.Calls.ClearsDirect.Contains(offset))
        {
            // A direct call in the protected block may have thrown before its callee took the request, or while a
            // suspension was being built. Only a throw leaves anything to drop, so a finally's copies for its normal exits
            // leave the drop out (FinallyCloner, RuntimeAsyncInterruptedDropClassifier).
            elements.Add(Call(_members().Resolve(RuntimeAsyncMember.Helper("DropInterrupted"))));
        }
        if (entries.LoopAt.TryGetValue(offset, out var loop))
        {
            elements.AddRange([
                Load(state),
                Branch(CilOperation.BranchIfFalse, loop.Body),
                .. _dispatch.Emit(state, routes.At(loop), loop.Body),
                Mark(loop.Body),
            ]);
        }
        if (!entries.NestedRuns.TryGetValue(offset, out var runs)) return [.. elements];
        foreach (var run in runs)
        {
            // A label names the next instruction, so the enclosing dispatch's end, marked just before, names this nop rather
            // than the nested block's first instruction.
            if (run.Point is { } inner) elements.Add(Mark(inner.Entry));
            elements.AddRange([Op(CilOperation.Nop), Mark(run.Start)]);
            if (run.Point is not { } point) continue;
            elements.AddRange([
                Load(state),
                Branch(CilOperation.BranchIfFalse, point.Body),
                .. _dispatch.Emit(state, routes.At(point), point.Body),
                Mark(point.Body),
            ]);
        }
        return [.. elements];
    }
}
