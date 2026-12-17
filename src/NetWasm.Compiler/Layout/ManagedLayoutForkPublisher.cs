// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

// Publishes what the workers' layout forks added since the last publication to the original and to every other fork.
// Only additions are read: each state's maps keep their keys in the order they were added (AddedLayouts), and a fork
// can neither change nor drop a layout, so a publication costs what the window added, not every layout once per worker
// (the whole-state checks and copies took 11.7 s of the issue-253 SampleApp's O0 emission on an i7, every window of
// bodies reading every layout once per worker). Nothing is published where two workers resolved one key differently or
// a completed layout lacks its value layout.
internal sealed class ManagedLayoutForkPublisher : IManagedLayoutForkPublisher
{
    private readonly ManagedValueLayoutState _original;
    private readonly IReadOnlyList<ManagedValueLayoutState> _workers;
    // How much of each state was published (or had been, for the original, when the forks were made).
    private Marks _originalMarks;
    private readonly Marks[] _workerMarks;
    // The original's completed layouts checked for their value layout.
    private int _checkedCompleted;

    public ManagedLayoutForkPublisher(ManagedValueLayoutState original, IReadOnlyList<ManagedValueLayoutState> workers)
    {
        _original = original ?? throw new ArgumentNullException(nameof(original));
        _workers = workers ?? throw new ArgumentNullException(nameof(workers));
        _originalMarks = Marks.Of(original);
        // Each fork starts as the original: what it holds past the original's layouts it added itself.
        foreach (var worker in workers) RequireBaseline(original, worker);
        _workerMarks = new Marks[workers.Count];
        Array.Fill(_workerMarks, _originalMarks);
    }

    private static void RequireBaseline(ManagedValueLayoutState original, ManagedValueLayoutState worker)
    {
        if (!Starts(original.Fields, worker.Fields) || !Starts(original.ConstructedFields, worker.ConstructedFields) ||
            !Starts(original.Values, worker.Values) ||
            !original.CompletedMetadataLayouts.Added.SequenceEqual(
                worker.CompletedMetadataLayouts.Added.Take(original.CompletedMetadataLayouts.Count)))
        {
            throw new InvalidOperationException("A layout fork does not start as the original.");
        }
    }

    private static bool Starts<TKey, TValue>(AddedLayouts<TKey, TValue> original, AddedLayouts<TKey, TValue> worker)
        where TKey : notnull
    {
        if (worker.Count < original.Count) return false;
        for (var index = 0; index < original.Count; index++)
        {
            var key = original.Added[index];
            if (!original.Comparer.Equals(key, worker.Added[index]) || !Equivalent(original[key], worker[key])) return false;
        }
        return true;
    }

    public void Publish()
    {
        if (Marks.Of(_original) != _originalMarks)
            throw new InvalidOperationException("Shared layout state changed during parallel work.");
        var fields = Merge(_original.Fields, static state => state.Fields, static marks => marks.Fields);
        var constructedFields = Merge(_original.ConstructedFields, static state => state.ConstructedFields,
            static marks => marks.ConstructedFields);
        var values = Merge(_original.Values, static state => state.Values, static marks => marks.Values);
        var completed = new List<CliTypeIdentity>();
        var completing = new HashSet<CliTypeIdentity>();
        for (var worker = 0; worker < _workers.Count; worker++)
        {
            var added = _workers[worker].CompletedMetadataLayouts.Added;
            for (var index = _workerMarks[worker].Completed; index < added.Count; index++)
            {
                if (!_original.CompletedMetadataLayouts.Contains(added[index]) && completing.Add(added[index]))
                    completed.Add(added[index]);
            }
        }
        var originalCompleted = _original.CompletedMetadataLayouts.Added;
        for (var index = _checkedCompleted; index < originalCompleted.Count; index++)
            RequireValueLayout(originalCompleted[index], values);
        foreach (var type in completed) RequireValueLayout(type, values);

        Apply(_original, fields, constructedFields, values, completed);
        foreach (var worker in _workers) Apply(worker, fields, constructedFields, values, completed);
        _originalMarks = Marks.Of(_original);
        for (var index = 0; index < _workers.Count; index++) _workerMarks[index] = Marks.Of(_workers[index]);
        _checkedCompleted = _original.CompletedMetadataLayouts.Count;
    }

    // What the workers added since their last publication that the original lacks, in worker order and each worker's
    // order of adding; two workers must have resolved a key alike.
    private Additions<TKey, TValue> Merge<TKey, TValue>(AddedLayouts<TKey, TValue> published,
        Func<ManagedValueLayoutState, AddedLayouts<TKey, TValue>> map, Func<Marks, int> mark) where TKey : notnull
    {
        var additions = new Additions<TKey, TValue>(published.Comparer);
        for (var worker = 0; worker < _workers.Count; worker++)
        {
            var layouts = map(_workers[worker]);
            var added = layouts.Added;
            for (var index = mark(_workerMarks[worker]); index < added.Count; index++)
            {
                var key = added[index];
                var value = layouts[key];
                if (published.TryGetValue(key, out var existing) || additions.Values.TryGetValue(key, out existing))
                {
                    if (!Equivalent(existing, value))
                        throw new InvalidOperationException("Workers resolved conflicting layouts.");
                    continue;
                }
                additions.Values.Add(key, value);
                additions.Order.Add(key);
            }
        }
        return additions;
    }

    private void RequireValueLayout(CliTypeIdentity type, Additions<CliTypeIdentity, ValueLayout> values)
    {
        if (!_original.Values.ContainsKey(type) && !values.Values.ContainsKey(type))
            throw new InvalidOperationException("Completed layout has no value layout.");
    }

    private static void Apply(ManagedValueLayoutState target, Additions<EntityKey, FieldLayout> fields,
        Additions<string, FieldLayout> constructedFields, Additions<CliTypeIdentity, ValueLayout> values,
        List<CliTypeIdentity> completed)
    {
        fields.AddTo(target.Fields);
        constructedFields.AddTo(target.ConstructedFields);
        values.AddTo(target.Values);
        foreach (var type in completed) target.CompletedMetadataLayouts.Add(type);
    }

    private static bool Equivalent<T>(T left, T right) =>
        left is ValueLayout first && right is ValueLayout second
            ? first.Type.Equals(second.Type) && first.Size == second.Size &&
                first.Alignment == second.Alignment &&
                first.ReferenceOffsets.SequenceEqual(second.ReferenceOffsets)
            : EqualityComparer<T>.Default.Equals(left, right);

    private sealed class Additions<TKey, TValue>(IEqualityComparer<TKey> comparer) where TKey : notnull
    {
        public Dictionary<TKey, TValue> Values { get; } = new(comparer);

        public List<TKey> Order { get; } = [];

        // A worker keeps a layout it resolved itself: it is the one published, or one equivalent to it.
        internal void AddTo(AddedLayouts<TKey, TValue> target)
        {
            foreach (var key in Order) target.TryAdd(key, Values[key]);
        }
    }

    private readonly record struct Marks(int Fields, int ConstructedFields, int Values, int Completed)
    {
        public static Marks Of(ManagedValueLayoutState state) => new(state.Fields.Count, state.ConstructedFields.Count,
            state.Values.Count, state.CompletedMetadataLayouts.Count);
    }
}
