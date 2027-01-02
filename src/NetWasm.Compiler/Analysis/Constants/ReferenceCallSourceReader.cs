// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A constrained virtual call is left out: its sources are never known (NonNullCalls.Sources).
internal sealed class ReferenceCallSourceReader(ICalledMethodResolver calls) : IReferenceCallSourceReader
{
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public ReferenceCallSources Read(ManagedMethodBody method, IReadOnlyDictionary<string, DispatchCallSiteModel> sites,
        ReferenceCallSources? known = null)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(sites);
        if (known is not null) return Updated(known, sites);
        var sources = ImmutableArray.CreateBuilder<ReferenceCallSource>();
        foreach (var block in method.ControlFlow.Graph.Blocks)
        {
            for (var position = 0; position < block.Instructions.Length; position++)
            {
                var instruction = block.Instructions[position];
                if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
                    _calls.Resolve(instruction) is not { } target ||
                    target.Signature.ReturnType != CliValueKind.ManagedReference) continue;
                if (NonNullCalls.Direct(block.Instructions, position, target))
                {
                    sources.Add(new(target.CanonicalName, null, default));
                }
                else if (!NonNullCalls.Constrained(block.Instructions, position))
                {
                    var site = NonNullCalls.SiteKey(method.Method, instruction);
                    sources.Add(new(null, site, NonNullCalls.Targets(site, sites)));
                }
            }
        }
        return new(sources.ToImmutable());
    }

    // Only a site's targets can differ. They are mostly the same array in the next program, and otherwise compared by
    // name.
    private static ReferenceCallSources Updated(ReferenceCallSources known, IReadOnlyDictionary<string, DispatchCallSiteModel> sites)
    {
        ImmutableArray<ReferenceCallSource>.Builder? changed = null;
        for (var index = 0; index < known.Calls.Length; index++)
        {
            if (known.Calls[index].Site is not { } site) continue;
            var targets = NonNullCalls.Targets(site, sites);
            if (Same(known.Calls[index].Targets, targets)) continue;
            changed ??= known.Calls.ToBuilder();
            changed[index] = known.Calls[index] with { Targets = targets };
        }
        return changed is null ? known : new(changed.ToImmutable());
    }

    private static bool Same(ImmutableArray<DispatchTargetModel> known, ImmutableArray<DispatchTargetModel> targets)
    {
        if (known == targets) return true;
        if (known.IsDefault || targets.IsDefault || known.Length != targets.Length) return false;
        for (var index = 0; index < known.Length; index++)
        {
            if (known[index].Method.CanonicalName != targets[index].Method.CanonicalName) return false;
        }
        return true;
    }
}
