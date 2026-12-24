// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class CompletingAwaitSplitter : ICompletingAwaitSplitter
{
    private readonly IRuntimeAsyncSuspensionFacts _suspensions;
    private readonly IReturnedResultChecker _returned;

    public CompletingAwaitSplitter(IRuntimeAsyncSuspensionFacts suspensions, IReturnedResultChecker returned)
    {
        _suspensions = suspensions ?? throw new ArgumentNullException(nameof(suspensions));
        _returned = returned ?? throw new ArgumentNullException(nameof(returned));
    }

    public RuntimeAsyncSiteSplit Split(CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites)
    {
        var completing = new Dictionary<int, RuntimeAsyncSite>();
        if (sites.Any(site => site.DirectCallOffset is not null))
        {
            var calls = new Dictionary<int, CilInstruction>(body.Instructions.Length);
            foreach (var instruction in body.Instructions) calls[instruction.Offset] = instruction;
            foreach (var site in sites)
            {
                if (site.DirectCallOffset is { } call &&
                    calls[call].Operand is CilOperand.MethodInstance { Value: var callee } && !_suspensions.CanSuspend(callee))
                {
                    completing.Add(site.Offset, site with { TakesReturned = _returned.Check(callee) });
                }
            }
        }
        // The awaits that can suspend are numbered from 1; a method with none is never resumed and has no frame.
        if (completing.Count != 0)
        {
            sites = [.. sites.Where(site => !completing.ContainsKey(site.Offset))
                .Select((site, index) => site with { Number = index + 1 })];
        }
        return new(sites, completing);
    }
}
