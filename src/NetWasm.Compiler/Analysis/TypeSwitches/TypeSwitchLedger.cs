// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// One closure build's comparisons with typeof: the types whose Type object the program can make so far, the groups that
// wait for their type, and the groups opened, in order. A type's Type object exists for a run-time type (a typeof, a type
// handle, an exact GetType(), a member descriptor's type), for an allocated or uninitialized object's type and a
// marshalled structure, and for the element of an array type the program has (the seeds); a type fact read makes the
// types the type facts closure plans from them; a scan of the type table makes every type's
// (TypeObjectProducibilityAnalyzer, which checks the final program). Each seed is planned once under the reads it was
// planned for, and the reads grow at most once per kind, so the planning is linear in the seeds. Each group is filed
// once and opened at most once.
internal sealed class TypeSwitchLedger
{
    private readonly HashSet<CliTypeIdentity> _seeds = [];
    private readonly List<CliTypeIdentity> _seedOrder = [];
    private readonly HashSet<CliTypeIdentity> _seen = [];
    private int _planned;
    private RuntimeTypeFactsClosure? _closure;

    // The groups that wait for each type, in the order they were filed.
    internal Dictionary<CliTypeIdentity, List<(TypeSwitchMethod Method, int Group)>> Waiting { get; } = [];

    // The types whose groups can open, in the order they could.
    internal Queue<CliTypeIdentity> Opening { get; } = new();

    // Each method with comparisons, by canonical name.
    internal Dictionary<string, TypeSwitchMethod> Methods { get; } = new(StringComparer.Ordinal);

    // The groups opened, in order: the receiver flow releases the calls it held in them.
    internal List<(string Method, int Group)> Opened { get; } = [];

    // The dispatched calls in every group, opened or not, by site key: the receiver flow summarizes such a call as the
    // dispatch it is once its group opens.
    internal HashSet<string> GuardedDispatchSites { get; } = new(StringComparer.Ordinal);

    // Whether the program reaches a scan of the type table, which can make any type's Type object.
    internal bool Scans { get; private set; }

    internal bool CanMake(CliTypeIdentity type) => Scans || _seen.Contains(type);

    // A type whose Type object the program makes.
    internal void See(CliTypeIdentity type)
    {
        if (!_seeds.Add(type)) return;
        _seedOrder.Add(type);
        Mark(type);
    }

    // The program reaches a scan of the type table: every group can open, in the order of its type's name.
    internal void Scan()
    {
        if (Scans) return;
        Scans = true;
        foreach (var type in Waiting.Keys.OrderBy(type => type.CanonicalName, StringComparer.Ordinal)) Opening.Enqueue(type);
    }

    // Whether a group can open, or a seed waits to be planned for a group that waits.
    internal bool HasWork(RuntimeTypeFactReads reads) =>
        Opening.Count != 0 || Waiting.Count != 0 && (_planned < _seedOrder.Count || _closure is null || _closure.Reads != reads);

    // Plans the type facts the reads give the seeds not yet planned under them; nothing while no group waits.
    internal void Plan(IRuntimeTypeFactsClosurePlanner planner, RuntimeTypeFactReads reads)
    {
        ArgumentNullException.ThrowIfNull(planner);
        if (Waiting.Count == 0) return;
        if (_closure is null || _closure.Reads != reads)
        {
            _closure = new RuntimeTypeFactsClosure(reads);
            _planned = 0;
        }
        if (_planned == _seedOrder.Count) return;
        var seeds = ImmutableArray.CreateRange(_seedOrder.Skip(_planned));
        _planned = _seedOrder.Count;
        foreach (var type in planner.Plan(seeds, _closure)) Mark(type);
    }

    // A method's groups: those in no other group wait for their type.
    internal void File(ReachableMethodAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        if (analysis.TypeSwitchGroups.IsEmpty) return;
        var method = new TypeSwitchMethod(analysis);
        Methods.Add(analysis.Method.CanonicalName, method);
        foreach (var group in analysis.TypeSwitchGroups)
        {
            foreach (var dispatch in group.Instructions.Dispatches) GuardedDispatchSites.Add(dispatch.Key);
        }
        for (var group = 0; group < analysis.TypeSwitchGroups.Length; group++)
        {
            if (analysis.TypeSwitchGroups[group].Parent < 0) File(method, group);
        }
    }

    // A group opens, at most once.
    internal void Open(TypeSwitchMethod method, int group)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.Open[group])
        {
            throw new InvalidOperationException(
                $"The comparison with typeof in {method.Analysis.Method.CanonicalName} (group {group}) opened twice.");
        }
        method.Open[group] = true;
        Opened.Add((method.Analysis.Method.CanonicalName, group));
    }

    // A group waits for its type, which may already be made.
    internal void File(TypeSwitchMethod method, int group)
    {
        ArgumentNullException.ThrowIfNull(method);
        var type = method.Analysis.TypeSwitchGroups[group].Type;
        if (!Waiting.TryGetValue(type, out var waiting)) Waiting.Add(type, waiting = []);
        waiting.Add((method, group));
        if (CanMake(type)) Opening.Enqueue(type);
    }

    private void Mark(CliTypeIdentity type)
    {
        if (_seen.Add(type) && Waiting.ContainsKey(type)) Opening.Enqueue(type);
    }
}

// A method's comparisons with typeof in one closure build: which groups opened, and the groups in each.
internal sealed class TypeSwitchMethod
{
    internal TypeSwitchMethod(ReachableMethodAnalysis analysis)
    {
        Analysis = analysis;
        var groups = analysis.TypeSwitchGroups;
        Open = new bool[groups.Length];
        var children = new List<int>?[groups.Length];
        for (var group = 0; group < groups.Length; group++)
        {
            if (groups[group].Parent >= 0) (children[groups[group].Parent] ??= []).Add(group);
        }
        Children = [.. children.Select(static list => list is null ? ImmutableArray<int>.Empty : [.. list])];
    }

    internal ReachableMethodAnalysis Analysis { get; }

    internal bool[] Open { get; }

    internal ImmutableArray<ImmutableArray<int>> Children { get; }
}
