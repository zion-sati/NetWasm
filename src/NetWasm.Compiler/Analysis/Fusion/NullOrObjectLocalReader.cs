// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Every store of the local stores null or a load of one other local, whose one store is of a new object.
internal sealed class NullOrObjectLocalReader(
    INonFallthroughEntryFinder entries,
    ILocalUseReader uses,
    IReplaceableConstructionReader constructions) : INullOrObjectLocalReader
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));

    public ImmutableArray<NullOrObjectLocal> Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var uses = _uses.Read(body);
        var entered = _entries.Find(body);
        return
        [
            .. uses.Keys.Where(local => !body.PinnedLocals.Contains(local) && body.Locals[local] == CliValueKind.ManagedReference).Order()
                .Select(local => Candidate(body.Instructions, uses, entered, local)).OfType<NullOrObjectLocal>(),
        ];
    }

    private NullOrObjectLocal? Candidate(
        ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, LocalUses> uses, IReadOnlySet<int> entered, int local)
    {
        var (loads, stores, addresses) = uses[local];
        if (!addresses.IsEmpty || stores.Any(store => entered.Contains(instructions[store].Offset))) return null;
        var nulls = stores.Where(store => instructions[store - 1].Operation == CilOperation.LoadNull).ToImmutableArray();
        var objects = stores.Except(nulls).ToImmutableArray();
        // With no store of null the local is another name of the object, which other rules read.
        if (nulls.IsEmpty || objects.IsEmpty || objects.Any(store => instructions[store - 1].Operation != CilOperation.LoadLocal)) return null;
        var sources = objects.Select(store => ((CilOperand.Index)instructions[store - 1].Operand).Value).Distinct().ToArray();
        if (sources is not [var source] || uses[source] is not { Stores: [var made], Addresses.IsEmpty: true } ||
            _constructions.Read(instructions[made - 1]) is not { Type: var type })
        {
            return null;
        }
        var tests = loads.Where(load => instructions[load + 1].Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse &&
            !entered.Contains(instructions[load + 1].Offset)).ToImmutableArray();
        return new(local, source, type, made, nulls, objects, tests, [.. loads.Except(tests)]);
    }
}
