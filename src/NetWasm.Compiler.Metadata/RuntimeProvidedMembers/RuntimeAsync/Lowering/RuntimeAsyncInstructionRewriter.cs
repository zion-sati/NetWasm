// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncInstructionRewriter : IRuntimeAsyncInstructionRewriter
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;
    private readonly IRuntimeAsyncDirectSiteEmitter _directSites;
    private readonly IRuntimeAsyncCompletingAwaitEmitter _completing;
    private readonly IRuntimeAsyncAwaitEmitter _awaits;
    private readonly IRuntimeAsyncSuspensionReturnEmitter _returns;
    private readonly bool _marksSuspendPaths;

    public RuntimeAsyncInstructionRewriter(
        Func<IRuntimeAsyncMemberResolver> members,
        IRuntimeAsyncDirectSiteEmitter directSites,
        IRuntimeAsyncCompletingAwaitEmitter completing,
        IRuntimeAsyncAwaitEmitter awaits,
        IRuntimeAsyncSuspensionReturnEmitter returns,
        bool marksSuspendPaths)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
        _directSites = directSites ?? throw new ArgumentNullException(nameof(directSites));
        _completing = completing ?? throw new ArgumentNullException(nameof(completing));
        _awaits = awaits ?? throw new ArgumentNullException(nameof(awaits));
        _returns = returns ?? throw new ArgumentNullException(nameof(returns));
        _marksSuspendPaths = marksSuspendPaths;
    }

    public ImmutableArray<CilBodyElement> Rewrite(RuntimeAsyncRewriteRequest request, CilBodyElement element, int offset)
    {
        var calls = request.Calls;
        if (calls.Dropped.Contains(offset)) return [];
        // Whichever override runs takes the call directly if it is lowered; any other declines it.
        if (calls.Virtual.Contains(offset))
            return [Call(_members().Resolve(RuntimeAsyncMember.Helper("CallDirectVirtual"))), element];
        if (calls.Direct.Contains(offset) &&
            element is CilBodyElement.Instruction { Operand: CilOperand.MethodInstance { Value: var callee } } call)
        {
            return _directSites.Emit(new RuntimeAsyncDirectSite(callee, call));
        }
        if (request.Split.Completing.TryGetValue(offset, out var completed))
            return _completing.Emit(completed, element.Source);
        if (request.SiteAt.TryGetValue(offset, out var site))
        {
            // How this await's suspension ends: it returns where it is, as desktop's suspension block does (async.cpp's
            // CreateSuspensionBlock, BBJ_RETURN), with the suspension exit's steps copied. The return leaves the method's
            // protected blocks and runs none of their handlers (CilInstruction.Suspends), and the method's catch, which
            // encloses it, turns a throw from those steps into a Normal call's faulted task, as the thunk's catch does.
            var suspensionReturn = _returns.Emit(request.Method, request.Locals, new CilBodyElement.SuspensionReturn());
            return _awaits.Emit(new RuntimeAsyncAwaitRequest(site, request.Method, request.Frames!, request.Frame!,
                request.Locals, _marksSuspendPaths && !request.Dispatch.InLoops.Contains(site.Offset), suspensionReturn,
                element.Source));
        }
        if (element is CilBodyElement.Instruction { Operation: CilOperation.Return })
        {
            var leave = Branch(CilOperation.Leave, request.Exits.Completion) with { Source = element.Source };
            return request.Locals.Result is { } result ? [Store(result) with { Source = element.Source }, leave] : [leave];
        }
        // A branch back to where nested protected blocks start goes to the innermost one's start.
        return element is CilBodyElement.Branch branch &&
            request.Dispatch.Entries.InnermostStarts.TryGetValue(branch.Target, out var innermost) &&
            offset >= innermost.Start && offset < innermost.End
                ? [branch with { Target = innermost.Label }]
                : [element];
    }
}
