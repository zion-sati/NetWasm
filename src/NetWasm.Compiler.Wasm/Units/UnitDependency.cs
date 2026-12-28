// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>What a recorded query asked; its key names the argument stably across compiles.</summary>
internal enum UnitQueryKind
{
    ObjectLayout,
    ObjectLayoutLookup,
    ObjectLayoutOfDefinition,
    StringTypeId,
    TypeTypeId,
    ValueLayout,
    InstanceField,
    InstanceFieldOfDefinition,
    StaticField,
    StaticFieldOfDefinition,
    StringLayout,
    StaticDataEnd,
    StaticRootTable,
    DataSegments,
    TypeTable,
    TypeObjectAddress,
    TypeObjectCache,
    MethodDescriptorAddress,
    FieldDescriptorAddress,
    MemberDescriptorOffsets,
    ExceptionObject,
    TypeDescriptors,
    ConstructedTypeDescriptors,
    ValueTypeDescriptors,
    MetadataTypeDescriptors,
    ManagedCallSite,
    ByRefEffects,
    DispatchCallSite,
    TypeTestSite,
    RootMap,
    EnumMetadata,
    StaticInitializerGuard,
    ExceptionMetadata,
    StackTraceDirectMethodId,
    StackTraceConstructedMethodId,
    StackTraceLocationSymbols,
    TargetPlans,
    FunctionAddress,
    CallableMethods,
    Finalizable,
    DelegateTypes,
    // Root-map analysis: whether a callee may allocate.
    AllocatingMethod,
    AllocatingConstructedMethod,
    // The runtime type data tables the descriptor source publishes with its descriptors.
    StructMarshalling,
    UninitializedObjectTypes,
    // Where the static strings start and end.
    StringLiterals,
    // The module's plans whose entries name the program's own methods, read by the calls and bodies that need them.
    HostCallback,
    JavaScriptAsyncBinding,
    ObjectArrayDelegateAdapter,
    MemberExecution,
    NativeImport,
    NativeCallback,
    // What a test for a type compares with; the types it matches are in the site's answer.
    TypeTestRuns,
    // The fields the compiler reads for a struct that does not override Equals or GetHashCode, and the methods it asks.
    StructEquality,
    StructHashCode,
}

/// <summary>
/// One query a unit's emission made, what tells the answer it got from others and the answer
/// itself: the value the provider returned, or, for a unit read back from a store, the
/// value as the store encoded it (<see cref="UnitEncodedValue"/>).
/// </summary>
internal readonly record struct UnitDependency(UnitQueryKind Kind, string Key, UnitAnswer Answer)
{
    public object? Value { get; init; }
}

/// <summary>An answer as a store encoded it, and where its numbers are.</summary>
internal sealed record UnitEncodedValue(byte[] Bytes, ImmutableArray<UnitEncodedNumber> Numbers);

/// <summary>A keyed lookup's answer: whether the key was found, and what it found.</summary>
internal readonly record struct UnitLookup<T>(bool Found, T? Value);

internal interface IUnitDependencyRecorder
{
    void Record(UnitQueryKind kind, string key, UnitAnswer answer, object? value = null);
}

/// <summary>
/// The queries one worker's current method makes. Confined to the worker's thread: a
/// method's emission runs start to finish on it, so no synchronization is needed.
/// </summary>
internal sealed class UnitDependencyLog : IUnitDependencyRecorder
{
    // One table, cleared for each method, so its capacity is grown once per worker. A query already recorded is found
    // with one lookup.
    private readonly Dictionary<(UnitQueryKind Kind, string Key), (UnitAnswer Answer, object? Value)> _table =
        new(UnitQueryKeyComparer.Instance);
    private Dictionary<(UnitQueryKind Kind, string Key), (UnitAnswer Answer, object? Value)>? _answers;

    // The sort keys of End, grown once per worker like the table: only the answers are kept.
    private DependencyOrder[] _order = [];

    internal void Begin()
    {
        _table.Clear();
        _answers = _table;
    }

    // The method's queries by kind, then by the XXH3 of their key, then by the key where two hashes meet: one order in
    // every process. Emission asks some of them while enumerating a collection ordered by string hashes, which differ
    // between processes, so the order they were asked in would make the store differ between two compiles of the same
    // program. Keys share long prefixes (canonical names), so ordering them by the key itself cost the issue-253
    // SampleApp 14 s of the emission's CPU on four cores.
    internal ImmutableArray<UnitDependency> End()
    {
        var answers = _answers ?? throw new InvalidOperationException("No method is being recorded.");
        _answers = null;
        var dependencies = new UnitDependency[answers.Count];
        if (_order.Length < answers.Count) _order = new DependencyOrder[Math.Max(answers.Count, _order.Length * 2)];
        var order = _order;
        var index = 0;
        foreach (var ((kind, key), (answer, value)) in answers)
        {
            order[index] = new(kind, XxHash3.HashToUInt64(MemoryMarshal.AsBytes(key.AsSpan())), key);
            dependencies[index++] = new(kind, key, answer) { Value = value };
        }
        Array.Sort(order, dependencies, 0, dependencies.Length, DependencyOrderComparer.Instance);
        // Keys left from an earlier method would keep its strings alive.
        Array.Clear(order, 0, dependencies.Length);
        return Answers = ImmutableCollectionsMarshal.AsImmutableArray(dependencies);
    }

    private readonly record struct DependencyOrder(UnitQueryKind Kind, ulong Hash, string Key);

    private sealed class DependencyOrderComparer : IComparer<DependencyOrder>
    {
        internal static readonly DependencyOrderComparer Instance = new();

        public int Compare(DependencyOrder left, DependencyOrder right) =>
            left.Kind != right.Kind ? ((int)left.Kind).CompareTo((int)right.Kind)
            : left.Hash != right.Hash ? left.Hash.CompareTo(right.Hash)
            : string.CompareOrdinal(left.Key, right.Key);
    }

    // What the last recorded method asked, kept after End.
    internal ImmutableArray<UnitDependency> Answers { get; private set; } = [];

    public void Record(UnitQueryKind kind, string key, UnitAnswer answer, object? value = null)
    {
        // Outside a recorded method (planning, generated helpers) queries are not unit inputs.
        if (_answers is null) return;
        ref var recorded = ref CollectionsMarshal.GetValueRefOrAddDefault(_answers, (kind, key), out var exists);
        if (!exists)
            recorded = (answer, value);
        else if (recorded.Answer != answer)
            throw new InvalidOperationException(
                $"Query {kind} '{key}' answered differently within one method.");
    }
}
