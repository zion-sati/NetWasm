// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

internal interface ICompiledUnitSymbolBinder
{
    // Names the planned module's functions for the units captured from it.
    void Bind(WasmModulePlan plan, ModuleDataPlan data, System.Collections.Generic.IReadOnlyList<WasmFunctionImport> imports,
        System.Collections.Generic.IEnumerable<StructuredMethod> methods);
}

internal interface ICompiledUnitPreparer
{
    // Readies the units of emissions about to be captured in this order (their answers encoded on all cores).
    void Prepare(IReadOnlyList<(string Identity, ManagedBodyEmission Emission)> emissions);
}

internal interface ICompiledUnitCapturer
{
    // Keeps a method's emission as a unit when it can be rebound and validated later.
    void Capture(string identity, ManagedBodyEmission emission, StructuredMethod method, MethodRootMap rootMap);
}

internal interface ICompiledUnitPublisher
{
    void Publish();
}

internal sealed class CompiledUnitSymbolBinder(
    CompiledUnitState state,
    IWasmFunctionSymbolBuilder symbols) : ICompiledUnitSymbolBinder
{
    public void Bind(WasmModulePlan plan, ModuleDataPlan data, System.Collections.Generic.IReadOnlyList<WasmFunctionImport> imports,
        System.Collections.Generic.IEnumerable<StructuredMethod> methods)
    {
        if (state.Directory is null)
            return;
        state.Symbols = symbols.Build(plan, data, imports);
        var functions = new List<KeyValuePair<string, int>>(state.Inputs.Bodies.Count);
        foreach (var (identity, body) in state.Inputs.Bodies)
        {
            if (plan.FunctionIndices.TryGetConstructedMethod(identity, out var index) ||
                plan.FunctionIndices.TryGetMethod(body.Method.Definition.Key, out index))
            {
                functions.Add(new(identity, index.Value));
            }
        }
        state.FunctionIndices = UnitFunctionIndices.Write(functions, imports.Count);
    }
}

internal sealed class CompiledUnitPreparer(CompiledUnitState state) : ICompiledUnitPreparer
{
    public void Prepare(IReadOnlyList<(string Identity, ManagedBodyEmission Emission)> emissions)
    {
        ArgumentNullException.ThrowIfNull(emissions);
        if (state.Directory is null) return;
        var units = new List<(string Identity, ImmutableArray<UnitDependency> Dependencies)>(emissions.Count);
        foreach (var (identity, emission) in emissions)
        {
            // Those the capturer keeps: emitted, not restored, and without a filter environment; then the facts of its
            // root map, when this compile recorded them, which the capturer keeps with it.
            if (emission.Unit is not null || !emission.Environment.IsEmpty) continue;
            units.Add((identity, emission.Dependencies));
            if (state.RootMapDependencies.TryGetValue(identity, out var rootMap)) units.Add((identity, rootMap));
        }
        state.EmittedSegments.Prepare(units);
    }
}

internal sealed class CompiledUnitCapturer(
    CompiledUnitState state,
    IWasmIndexOperandScanner scanner,
    IUnitNumberPlacer numbers,
    IUnitExceptionGroupDescriber exceptionGroups) : ICompiledUnitCapturer
{
    // The facts a root map taken from a unit was built from; none if that unit cannot be read.
    private ImmutableArray<UnitDependency>? KeptRootMapDependencies(UnitLocation source)
    {
        try
        {
            return state.Store.Segments[source.Segment] is { } segment
                ? segment.Record(source.Offset).RootMapDependencies()
                : null;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    public void Capture(string identity, ManagedBodyEmission emission, StructuredMethod method, MethodRootMap rootMap)
    {
        ArgumentException.ThrowIfNullOrEmpty(identity);
        ArgumentNullException.ThrowIfNull(emission);
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(rootMap);
        System.Threading.Interlocked.Increment(ref emission.IsRestored ? ref state.Restored : ref state.Emitted);
        // A restored unit names its calls by symbol, so it serves the next compile where it is.
        if (emission.Unit is { } restored)
        {
            if (state.Directory is not null) state.Carried.Add(restored);
            return;
        }
        if (state.Directory is null) return;
        if (Unit(identity, emission, method, rootMap) is { } unit) state.EmittedSegments.Add(unit);
        else state.AskedWithoutUnit?.Add(emission.Dependencies.AddRange(state.RootMapDependencies.GetValueOrDefault(identity, [])));
    }

    // The method's unit; null where a later compile cannot take its body.
    private CompiledUnit? Unit(string identity, ManagedBodyEmission emission, StructuredMethod method, MethodRootMap rootMap)
    {
        // A filter environment is shared with the method's filter funclets; such methods
        // are not kept until a unit can carry one.
        if (!emission.Environment.IsEmpty) return null;
        ImmutableArray<WasmIndexOperand> operands;
        try
        {
            operands = scanner.Scan(emission.Function.Body);
        }
        catch (InvalidDataException)
        {
            return null;
        }
        var relocations = ImmutableArray.CreateBuilder<UnitRelocation>(operands.Length);
        foreach (var operand in operands)
        {
            string? symbol;
            if (operand.Space == WasmIndexSpace.Function)
            {
                if (!state.Symbols.ByIndex.TryGetValue(operand.Index, out symbol))
                    return null;
            }
            else
            {
                // The other index spaces (memories, tags, types) are fixed by the module's shape.
                symbol = $"{operand.Space}:{operand.Index}";
            }
            relocations.Add(new(operand.Offset, operand.Length, operand.Space, symbol, operand.IsSigned33));
        }
        if (!state.Inputs.Bodies.TryGetValue(identity, out var body) || state.Inputs.Of(identity, rootMap) is not { } input)
            return null;
        var groups = exceptionGroups.Describe(method, body.Body.ExceptionRegions);
        // The root map is kept with the facts its analysis read: recorded in this compile, or
        // those of the unit it was taken from.
        ImmutableArray<UnitDependency>? rootMapDependencies =
            state.RootMapDependencies.TryGetValue(identity, out var recorded) ? recorded :
            state.RootMapSources.TryGetValue(identity, out var source) ? KeptRootMapDependencies(source) : null;
        return new(identity, input, emission.Dependencies,
            ImmutableArray.Create(emission.Function.Body), relocations.MoveToImmutable(),
            emission.Record.Emission.WasmInstructionCount)
        {
            FunctionName = emission.Function.Name,
            Parameters = emission.Function.Type.Parameters,
            Result = emission.Function.Type.Result,
            MoreResults = emission.Function.Type.MoreResults,
            IsAggressiveInlining = emission.Function.IsAggressiveInlining,
            IsNoInlining = emission.Function.IsNoInlining,
            CallSites = emission.Function.CallSites,
            Numbers = new(numbers.Place(emission.Function.Body, emission.Numbers), emission.Numbers.Orders),
            EnvironmentKey = emission.EnvironmentKey,
            BlockEmissionCounts = emission.Record.Emission.OriginalBlockEmissionCounts,
            ExceptionGroups = groups,
            RootMap = rootMapDependencies is null ? null : UnitRootMapWriter.Write(rootMap),
            RootMapDependencies = rootMapDependencies ?? [],
        };
    }
}

/// <summary>
/// Keeps this compile's units for the next: restored units stay in their segments, emitted
/// units go into one new segment, and the manifest is replaced. Segments that are mostly
/// dead, and all but the largest once there are too many, are merged into the new segment,
/// so the store's size follows the program and each compile writes what it changed. The
/// change is left on the state for the pipeline to commit through its storage.
/// </summary>
internal sealed class CompiledUnitPublisher(CompiledUnitState state, IUnitAskedQueryReader askedQueries, IUnitRecordReader records)
    : ICompiledUnitPublisher
{
    private const int SegmentBudget = 16;

    private readonly IUnitAskedQueryReader _askedQueries = askedQueries ?? throw new ArgumentNullException(nameof(askedQueries));
    private readonly IUnitRecordReader _records = records ?? throw new ArgumentNullException(nameof(records));

    public void Publish()
    {
        if (state.Directory is null)
            return;
        try
        {
            state.Change = Prepare(state.Store);
        }
        finally
        {
            // Restored bodies were copied out; the old segments can be released before files move.
            state.Dispose();
        }
    }

    private UnitStoreChange Prepare(UnitStore store)
    {
        var carried = new HashSet<UnitLocation>(state.Carried);
        var emittedSegments = state.EmittedSegments;
        if (emittedSegments.Count == 0 && carried.Count == store.Count &&
            !store.Segments.OfType<UnitSegment>().Any(static segment => segment.Numbers.HasGiven))
            return new([], null, new HashSet<int>(), Summary(store.Count, store.Segments.Count)) { Compile = store.Compile };
        var emittedIdentities = emittedSegments.Identities.GetAlternateLookup<ReadOnlySpan<char>>();
        var segments = store.Segments;
        var live = new int[segments.Count];
        var kept = new List<UnitLocation>(carried.Count);
        foreach (var unit in carried)
        {
            if (segments[unit.Segment] is { } segment &&
                !emittedIdentities.Contains(segment.Record(unit.Offset).Identity))
            {
                kept.Add(unit);
                live[unit.Segment]++;
            }
        }
        kept.Sort(static (left, right) => left.Segment != right.Segment
            ? left.Segment.CompareTo(right.Segment)
            : left.Offset.CompareTo(right.Offset));
        var merge = new bool[segments.Count];
        var remaining = new List<int>();
        for (var segment = 0; segment < segments.Count; segment++)
        {
            if (live[segment] == 0) continue;
            if (live[segment] * 2 < store.UnitsAtWrite(segment)) merge[segment] = true;
            else remaining.Add(segment);
        }
        if (remaining.Count >= SegmentBudget)
        {
            var largest = remaining.MaxBy(segment => segments[segment]!.Length);
            foreach (var segment in remaining) merge[segment] = segment != largest;
        }
        // Emitted units are in the segments already, as emission captured them; merged units follow.
        foreach (var unit in kept)
        {
            if (merge[unit.Segment]) emittedSegments.Write(_records.Read(segments[unit.Segment]!, segments[unit.Segment]!.Record(unit.Offset)));
        }
        var added = emittedSegments.Segments(store.NextSequence);
        var manifestSegments = new List<UnitManifestSegment>();
        var entries = new List<UnitManifestEntry>(kept.Count + added.Sum(segment => segment.Count));
        foreach (var units in kept.Where(unit => !merge[unit.Segment]).GroupBy(static unit => unit.Segment, static unit => unit.Offset))
        {
            var segment = segments[units.Key]!;
            int[] offsets = [.. units];
            foreach (var offset in offsets)
                entries.Add(new(UnitStoreFormat.HashOf(segment.Record(offset).Identity), manifestSegments.Count, offset));
            manifestSegments.Add(new(segment.Sequence, store.UnitsAtWrite(units.Key), segment.Length, segment.QueryCount,
                _askedQueries.Read(segment, offsets), segment.Numbers.Kept())
            { Compile = segment.Compile });
        }
        foreach (var segment in added)
        {
            var ordinal = manifestSegments.Count;
            manifestSegments.Add(new(segment.Sequence, segment.Count, segment.Length, segment.QueryCount, UnitQueryBits.All(segment.QueryCount), []) { Compile = emittedSegments.Compile });
            foreach (var (hash, offset) in segment.Entries) entries.Add(new(hash, ordinal, offset));
        }
        return new(added,
            UnitManifestFormat.Write(manifestSegments, entries, store.NextSequence + added.Length, emittedSegments.Compile),
            manifestSegments.Select(segment => segment.Sequence).ToHashSet(),
            Summary(entries.Count, manifestSegments.Count))
        {
            Compile = emittedSegments.Compile,
        };
    }

    // A plain summary of the compile's reuse.
    private string Summary(int kept, int segments) =>
        $"restored {state.Restored} renumbered {state.Renumbered} emitted {state.Emitted} kept {kept} in {segments} segments; " +
        $"outlined {state.Outlined}; root maps {state.RestoredRootMaps}; " +
        $"missing {state.MissingUnits} input {state.InputChanged} symbols {state.UnresolvedSymbols} " +
        $"unbuildable {state.UnbuildableQueries} failed {state.ProviderFailures} changed {state.ChangedAnswers} " +
        $"corrupt {state.CorruptUnits}\n" +
        (state.Replay is { } replay ? replay.Describe() + "\n" : "") +
        "unbuildable: " + string.Join(", ", state.UnbuildableKinds.OrderByDescending(pair => pair.Value)
            .Select(pair => $"{pair.Key} {pair.Value}")) + "\n" +
        "not renumbered: " + string.Join(", ", state.FailedRenumberings.OrderBy(pair => pair.Key)
            .Select(pair => $"{pair.Key} {pair.Value}")) + "\n" +
        "changed: " + string.Join(", ", state.ChangedKinds.OrderByDescending(pair => pair.Value)
            .Select(pair => $"{pair.Key} {pair.Value}")) + "\n" +
        string.Concat(state.UnbuildableKeys.Keys.Order(StringComparer.Ordinal).Select(key => key + "\n"));
}

/// <summary>
/// The units a compile emits, written into the store's new segments as emission captures them. Emission captures
/// on one thread in the module's function order, so the segments' bytes repeat from compile to compile, and a
/// captured unit costs its encoded bytes in a segment that shares strings and query answers across all its units,
/// not a managed copy (Devolutions' Avalonia sample held 12 GB of captured units for a 5.4 GB store) nor a spool of
/// its own on disk (small spool segments repeated the shared answers and filled the disk on the three-app repro).
/// With a sealer, a segment that fills goes to the store's medium as the next one starts, so a compile holds one open
/// segment whatever its size (the three-app repro's segments held about 15 GB of its emission heap until the commit).
/// </summary>
// The segment capacity and the section limit default to the format's; tests make them small.
internal sealed class EmittedUnitSegments(
    long segmentCapacity = EmittedUnitSegments.SegmentCapacity,
    long sectionLimit = UnitSegmentWriter.SectionLimit,
    IUnitSegmentSealer? sealer = null,
    string? location = null,
    int firstSequence = 0,
    Guid compile = default)
{
    // A compile starts another segment once one reaches this length, so every segment stays well
    // inside the format's 32-bit offsets and an array's length, however many units it writes (issue 229).
    internal const long SegmentCapacity = 1L << 30;

    private readonly System.Threading.Lock _gate = new();
    // Sealed segments, then the open ones (one with a sealer), in sequence order.
    private readonly List<UnitStoreSegment> _sealed = [];
    private readonly List<UnitSegmentWriter> _writers = [new(sectionLimit) { Compile = compile }];
    private readonly HashSet<string> _identities = new(StringComparer.Ordinal);

    // The compile that writes the segments.
    internal Guid Compile => compile;

    // Units captured, including those no segment kept.
    internal int Count { get; private set; }

    // The identities of every unit captured.
    internal HashSet<string> Identities => _identities;

    // The segments still open, the last possibly empty.
    internal IReadOnlyList<UnitSegmentWriter> Writers => _writers;

    internal void Add(CompiledUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        lock (_gate)
        {
            Count++;
            _identities.Add(unit.Identity);
            Write(unit);
        }
    }

    // Readies the last segment for the units about to be added (UnitSegmentWriter.Prepare); a segment started while
    // they are added encodes their answers itself.
    internal void Prepare(IReadOnlyList<(string Identity, ImmutableArray<UnitDependency> Dependencies)> units)
    {
        ArgumentNullException.ThrowIfNull(units);
        lock (_gate)
        {
            _writers[^1].Prepare(units);
        }
    }

    // Adds a unit to the last segment, starting another when that one is at capacity or full; a unit
    // that fits no segment at all, or that a segment refuses, is not kept.
    internal void Write(CompiledUnit unit)
    {
        lock (_gate)
        {
            if (_writers[^1].Count != 0 && _writers[^1].Length >= segmentCapacity) Start();
            if (!_writers[^1].Add(unit, out var full) && full && _writers[^1].Count != 0)
            {
                Start();
                _writers[^1].Add(unit);
            }
        }
    }

    // Every segment with units, under its sequence counted from the first: the sealed ones, then the open ones.
    internal ImmutableArray<UnitStoreSegment> Segments(int first)
    {
        lock (_gate)
        {
            if (sealer is not null && first != firstSequence)
                throw new InvalidOperationException("Segments were sealed under other sequences than the store's next.");
            var segments = ImmutableArray.CreateBuilder<UnitStoreSegment>(_sealed.Count + _writers.Count);
            segments.AddRange(_sealed);
            foreach (var writer in _writers.Where(writer => writer.Count != 0))
            {
                segments.Add(UnitStoreSegment.Of(first + segments.Count, writer));
            }
            return segments.ToImmutable();
        }
    }

    // Starts another segment; with a sealer, the full one goes to the store's medium now.
    private void Start()
    {
        if (sealer is not null && location is not null)
        {
            var full = _writers[^1];
            var sequence = firstSequence + _sealed.Count;
            sealer.Seal(location, sequence, full);
            _sealed.Add(new(sequence, full.Count, full.Length, full.QueryCount, [.. full.Entries], Writer: null));
            _writers.Clear();
        }
        _writers.Add(new(sectionLimit) { Compile = compile });
    }
}
