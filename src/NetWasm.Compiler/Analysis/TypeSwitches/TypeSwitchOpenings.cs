// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeSwitchOpenings
{
    // The groups whose type's Type object the closure can now make, in the order their types became so and, for one
    // type, in the order they were filed; empty when none can open.
    ImmutableArray<(TypeSwitchMethod Method, int Group)> Take(TypeSwitchLedger switches, RuntimeTypeFactReads reads);
}

// Plans the type facts the program's reads give the types seen since the last look (TypeSwitchLedger.TakeUnplanned), then takes
// the groups that wait for the types that became seen.
internal sealed class TypeSwitchOpenings(IRuntimeTypeFactsClosurePlanner typeFacts) : ITypeSwitchOpenings
{
    private readonly IRuntimeTypeFactsClosurePlanner _typeFacts = typeFacts ?? throw new ArgumentNullException(nameof(typeFacts));

    public ImmutableArray<(TypeSwitchMethod Method, int Group)> Take(TypeSwitchLedger switches, RuntimeTypeFactReads reads)
    {
        ArgumentNullException.ThrowIfNull(switches);
        if (switches.TakeUnplanned(reads) is var (seeds, closure))
        {
            foreach (var type in _typeFacts.Plan(seeds, closure)) switches.SeePlanned(type);
        }
        var ready = ImmutableArray.CreateBuilder<(TypeSwitchMethod Method, int Group)>();
        while (switches.Opening.TryDequeue(out var type))
        {
            if (switches.Waiting.Remove(type, out var groups)) ready.AddRange(groups);
        }
        return ready.ToImmutable();
    }
}
