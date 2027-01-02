// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// One compile's compiled units: where they are kept, the last compile's store, the
/// module's function symbols once planned, and what this compile restored and emitted.
/// Units are off without a directory. Disposing the state releases the store.
/// </summary>
internal sealed class CompiledUnitState(string? directory) : IDisposable
{
    private WasmFunctionSymbols _symbols = WasmFunctionSymbols.Empty;
    private FrozenDictionary<string, uint>.AlternateLookup<ReadOnlySpan<char>> _bySymbol = WasmFunctionSymbols.Empty.BySpan;

    internal string? Directory { get; } = directory;
    // Whether restored methods are emitted as well and compared.
    internal bool Verifies { get; init; }
    // The assemblies whose edits the running program takes, which need all the compile's layouts kept; none in most compiles.
    internal IReadOnlySet<string> PatchableAssemblies { get; init; } = ImmutableHashSet<string>.Empty;
    // The methods whose code this compile has read so far.
    internal Func<ImmutableHashSet<EntityKey>> ReadMethods { get; init; } = static () => [];
    // The pipeline's structuring, for outlines whose units turn out stale.
    internal IWasmMethodLowerer? Structuring { get; init; }
    // What each unit's input is made of.
    internal CompiledUnitInputs Inputs { get; init; } = CompiledUnitInputs.None;

    internal WasmFunctionSymbols Symbols
    {
        get => _symbols;
        set
        {
            _symbols = value;
            _bySymbol = value.BySpan;
        }
    }

    // The units the last compile kept, opened before methods are structured.
    internal UnitStore Store { get; set; } = UnitStore.Empty;
    // What this compile keeps, once emission has published it; the pipeline commits it.
    internal UnitStoreChange? Change { get; set; }
    // Each method's function index in this compile's module, once its functions are bound.
    internal byte[]? FunctionIndices { get; set; }
    // The compile's instruction target, as the module emitter built it.
    internal InstructionModuleTarget? Target { get; set; }
    // The compile to keep once its result's facts are known (they are empty until then).
    internal UnitKeptCompile? Kept { get; set; }
    // Why it cannot be kept, where it cannot.
    internal string? KeepObstacle { get; set; }
    // The last compile to replay each emitted method against, when verification checks the
    // early cutoff's replay; set only when the cutoff applies.
    internal UnitReplay? Replay { get; set; }
    // Units restored in this compile; they stay where they are.
    internal ConcurrentBag<UnitLocation> Carried { get; } = [];
    // Units emitted in this compile, already in the store's segment format.
    internal EmittedUnitSegments EmittedSegments { get; init; } = new();
    // The program's identities by canonical name, built once if a query needs one.
    internal Lazy<UnitQueryArguments>? Program { get; set; }
    // Methods restored from their units in this compile.
    internal int Restored;
    // Those of them whose code took other numbers than the unit holds.
    internal int Renumbered;
    // Methods emitted in this compile while units were on.
    internal int Emitted;
    // Methods not structured before planning.
    internal int Outlined;
    // Methods whose root maps were taken from their units.
    internal int RestoredRootMaps;
    // The facts each analyzed method's root map was built from, by method identity.
    internal ConcurrentDictionary<string, ImmutableArray<UnitDependency>> RootMapDependencies { get; } =
        new(StringComparer.Ordinal);
    // What each method asked that keeps no unit (one with an exception filter), its root map's analysis included; null where
    // no later compile asks for it again.
    internal ConcurrentBag<ImmutableArray<UnitDependency>>? AskedWithoutUnit { get; init; }
    // The units methods' root maps were taken from, by method identity.
    internal ConcurrentDictionary<string, UnitLocation> RootMapSources { get; } = new(StringComparer.Ordinal);
    // Why units were not reused.
    internal int MissingUnits;
    internal int InputChanged;
    internal int UnresolvedSymbols;
    internal int UnbuildableQueries;
    internal int ProviderFailures;
    internal int ChangedAnswers;
    internal int CorruptUnits;
    // Units whose answers hold but whose code cannot take the numbers they have now, by why.
    internal ConcurrentDictionary<UnitRenumberingFailure, int> FailedRenumberings { get; } = new();
    internal ConcurrentDictionary<UnitQueryKind, int> UnbuildableKinds { get; } = new();
    // How many recorded queries of each kind answered differently, once per segment query.
    internal ConcurrentDictionary<UnitQueryKind, int> ChangedKinds { get; } = new();
    // A few unbuildable query keys, for the summary.
    internal ConcurrentDictionary<string, byte> UnbuildableKeys { get; } = new(StringComparer.Ordinal);

    public void Dispose()
    {
        Store.Dispose();
        Store = UnitStore.Empty;
    }

    // The function index a symbol names in this module, read without copying the symbol.
    internal bool TryResolve(ReadOnlySpan<char> symbol, out uint index) => _bySymbol.TryGetValue(symbol, out index);
}
