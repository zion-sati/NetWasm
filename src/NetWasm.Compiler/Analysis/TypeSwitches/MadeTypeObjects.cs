// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// The types whose Type object one closure build's program can make so far. A type's Type object exists for a run-time
// type (a typeof, a type handle, an exact GetType(), a member descriptor's type), for an allocated or uninitialized
// object's type and a marshalled structure, and for the element of an array type the program has (the seeds); a type
// fact read makes the types the type facts closure plans from them; a lookup of an instantiation of a definition the
// program names makes that definition's, with what their facts lead to; any other scan of the type table makes every type's
// (TypeObjectProducibilityAnalyzer, which checks the final program). Each seed is handed out for planning once under
// the reads it is planned for, and the reads grow at most once per kind, so the planning is linear in the seeds.
internal sealed class MadeTypeObjects
{
    private readonly HashSet<CliTypeIdentity> _seeds = [];
    private readonly List<CliTypeIdentity> _seedOrder = [];
    private readonly HashSet<CliTypeIdentity> _seen = [];
    private readonly InstantiatedDefinitions _definitions = new();
    private readonly HashSet<CliTypeIdentity> _lookups = [];
    private readonly Queue<CliTypeIdentity> _lookedUp = new();
    private int _planned;
    private RuntimeTypeFactsClosure? _closure;

    // Whether the program reaches a scan of the type table, which can make any type's Type object.
    internal bool Scans { get; set; }

    internal bool CanMake(CliTypeIdentity type) => Scans || _seen.Contains(type) || _definitions.Instantiates(type);

    // Whether the program looks an instantiation up whose definition it names, and whether one waits for its facts to be read.
    internal bool LooksUp => _lookups.Count != 0;

    internal bool HasLookedUp => _lookedUp.Count != 0;

    internal void AddLookup(CliTypeIdentity definition)
    {
        if (_lookups.Add(definition)) _lookedUp.Enqueue(definition);
    }

    // The definitions looked up since the last call.
    internal ImmutableArray<CliTypeIdentity> TakeLookedUp()
    {
        ImmutableArray<CliTypeIdentity> taken = [.. _lookedUp];
        _lookedUp.Clear();
        return taken;
    }

    // A definition any of whose instantiations the program can make the Type object of; whether it is new.
    internal bool AddDefinition(CliTypeIdentity definition) => _definitions.Add(definition);

    // A type whose Type object the program makes; whether no seed or type fact had made it before.
    internal bool AddSeed(CliTypeIdentity type)
    {
        if (!_seeds.Add(type)) return false;
        _seedOrder.Add(type);
        return _seen.Add(type);
    }

    // A type whose Type object a type fact read makes; whether no seed or type fact had made it before.
    internal bool AddPlanned(CliTypeIdentity type) => _seen.Add(type);

    // Whether a seed waits to have its type facts planned under the reads.
    internal bool HasUnplanned(RuntimeTypeFactReads reads) =>
        _planned < _seedOrder.Count || _closure is null || _closure.Reads != reads;

    // The seeds not yet planned under the reads, once, with the closure that knows what the earlier ones gave; null
    // where there is none.
    internal UnplannedTypeFacts? TakeUnplanned(RuntimeTypeFactReads reads)
    {
        if (_closure is null || _closure.Reads != reads)
        {
            _closure = new RuntimeTypeFactsClosure(reads);
            _planned = 0;
        }
        if (_planned == _seedOrder.Count) return null;
        var seeds = ImmutableArray.CreateRange(_seedOrder.Skip(_planned));
        _planned = _seedOrder.Count;
        return new(seeds, _closure);
    }
}

// Seeds whose type facts are to be planned, and the closure the plan extends.
internal sealed record UnplannedTypeFacts(ImmutableArray<CliTypeIdentity> Seeds, RuntimeTypeFactsClosure Closure);
