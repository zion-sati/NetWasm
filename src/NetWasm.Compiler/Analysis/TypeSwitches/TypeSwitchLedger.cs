// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// One closure build's comparisons with typeof: the groups that wait for the Type object of their type to be made
// (MadeTypeObjects), and the groups opened, in order. Each group is filed once and opened at most once.
internal sealed class TypeSwitchLedger
{
    private readonly MadeTypeObjects _made = new();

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

    // The methods whose bodies the finished build folded a comparison in, by canonical name (TypeSwitchFolder).
    internal HashSet<string> Folded { get; } = new(StringComparer.Ordinal);

    // Whether the program reaches a scan of the type table, which can make any type's Type object.
    internal bool Scans => _made.Scans;

    internal bool CanMake(CliTypeIdentity type) => _made.CanMake(type);

    // A type whose Type object the program makes.
    internal void See(CliTypeIdentity type)
    {
        if (_made.AddSeed(type)) Release(type);
    }

    // A type whose Type object a type fact read makes, planned from the types seen (TakeUnplanned).
    internal void SeePlanned(CliTypeIdentity type)
    {
        if (_made.AddPlanned(type)) Release(type);
    }

    // The program reaches a scan of the type table: every group can open, in the order of its type's name.
    internal void Scan()
    {
        if (_made.Scans) return;
        _made.Scans = true;
        foreach (var type in Waiting.Keys.OrderBy(type => type.CanonicalName, StringComparer.Ordinal)) Opening.Enqueue(type);
    }

    // Whether the program looks up an instantiation of a definition its bodies name.
    internal bool LooksUp => _made.LooksUp;

    // The program looks up an instantiation of the generic definition in the type table.
    internal void LookUp(CliTypeIdentity definition) => _made.AddLookup(definition);

    // The definitions looked up since the last call, whose instantiations' facts are to be read (ConstructionFactsReader).
    internal ImmutableArray<CliTypeIdentity> TakeLookedUp() => _made.TakeLookedUp();

    // The program can make the Type object of any instantiation of the definition: the groups that wait for one can open,
    // in the order of its name.
    internal void OpenConstructions(CliTypeIdentity definition)
    {
        if (!_made.AddDefinition(definition)) return;
        foreach (var type in Waiting.Keys.Where(CanMake).OrderBy(type => type.CanonicalName, StringComparer.Ordinal)) Opening.Enqueue(type);
    }

    // Whether a group can open, a lookup's facts wait to be read, or a seed waits to be planned for a group that waits.
    internal bool HasWork(RuntimeTypeFactReads reads) =>
        Opening.Count != 0 || _made.HasLookedUp || Waiting.Count != 0 && _made.HasUnplanned(reads);

    // The types seen whose type facts are not yet planned under the reads; none while no group waits.
    internal UnplannedTypeFacts? TakeUnplanned(RuntimeTypeFactReads reads) =>
        Waiting.Count == 0 ? null : _made.TakeUnplanned(reads);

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

    // The groups that wait for a type just made can open.
    private void Release(CliTypeIdentity type)
    {
        if (Waiting.ContainsKey(type)) Opening.Enqueue(type);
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
