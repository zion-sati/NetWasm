// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed record ModuleDataPlan(
    IReadOnlyDictionary<StructuredExceptionGroupKey, ExceptionGroupMetadata>
        ExceptionMetadata,
    ImmutableArray<FilterFunclet> FilterFunclets,
    ImmutableArray<DataSegment> DataSegments,
    IReadOnlyDictionary<string, StaticInitializerGuard> StaticInitializerGuards,
    int StaticDataEnd)
{
    public StaticInitializerFunctionPlan? StaticInitializerFunctions { get; init; }
    public int? NativeCallbackReadinessAddress { get; init; }
    // The sidecar descriptor and the CoreLib word the runtime initializer stores its address in.
    public int? SidecarDescriptorAddress { get; init; }
    public int? SidecarSlotAddress { get; init; }
    // The first address free after the data, below StaticDataEnd where a hot-reload build has room for edits.
    public int NextAddress { get; init; }
    // Each piece of the module's own data and where it is.
    public ImmutableArray<KeyValuePair<StaticDataKey, StaticDataPlacement>> Placements { get; init; } = [];
    // The numbers its filters have in the exception tables.
    public ImmutableDictionary<string, int> Filters { get; init; } = ImmutableDictionary<string, int>.Empty;
}

internal sealed class ModuleDataPlanner(
    IStaticDataLayout layouts,
    ITypeLayoutProvider types,
    IExceptionGroupEnumerator exceptionGroups,
    IStructuredExceptionGroupKeyFactory exceptionGroupKeys,
    IFilterFuncletPlanner filterFuncletPlanner,
    IStaticDataAllocatorFactory allocators) : IModuleDataPlanner
{
    public ModuleDataPlan Build(
        IEnumerable<StructuredMethodEmission> methods,
        IReadOnlyList<EntityKey> directInitializers,
        IReadOnlyList<string> constructedInitializers,
        bool reserveNativeCallbackReadiness,
        SidecarDescriptor? sidecars = null,
        ProgramNumbers? numbers = null)
    {
        var metadata = new Dictionary<StructuredExceptionGroupKey, ExceptionGroupMetadata>();
        var segments = layouts.DataSegments.ToList();
        numbers ??= ProgramNumbers.None;
        var filterFunclets = filterFuncletPlanner.Plan(methods, numbers.Filters);
        var space = new StaticDataSpace(Align4(layouts.StaticDataEnd)) { Kept = numbers.StaticData, Rooms = numbers.Rooms };
        var allocator = allocators.Create(space);

        foreach (var emission in methods)
        {
            foreach (var groupId in exceptionGroups.Enumerate(emission.Method))
            {
                var group = emission.Method.ExceptionGroups[groupId];
                AddExceptionGroup(
                    emission.Method,
                    group,
                    allocator,
                    metadata,
                    segments,
                    filterFunclets);
            }
        }

        var guards = ImmutableDictionary.CreateBuilder<string, StaticInitializerGuard>(
            StringComparer.Ordinal);
        foreach (var initializer in directInitializers
                     .OrderBy(key => key.Assembly.Name, StringComparer.Ordinal)
                     .ThenBy(key => key.MetadataToken))
        {
            var key = StaticInitializerGuard.KeyFor(initializer);
            guards.Add(key, new(ReserveWord(StaticDataKind.StaticInitializerGuard, key, allocator, segments), initializer, null));
        }
        foreach (var initializer in constructedInitializers.Order(StringComparer.Ordinal))
        {
            guards.Add(initializer, new(
                ReserveWord(StaticDataKind.StaticInitializerGuard, initializer, allocator, segments), null, initializer));
        }

        int? nativeCallbackReadinessAddress = reserveNativeCallbackReadiness
            ? ReserveWord(StaticDataKind.NativeCallbackReadiness, "", allocator, segments)
            : null;

        int? sidecarDescriptorAddress = null;
        if (sidecars is not null)
        {
            var bytes = sidecars.Encode();
            sidecarDescriptorAddress = allocator.Allocate(new(StaticDataKind.SidecarDescriptor, ""), Align4(bytes.Length), sizeof(int));
            segments.Add(new(sidecarDescriptorAddress.Value, [.. bytes]));
        }

        return new(
            metadata,
            filterFunclets.Funclets,
            [.. segments],
            guards.ToImmutable(),
            space.Next)
        {
            NativeCallbackReadinessAddress = nativeCallbackReadinessAddress,
            SidecarDescriptorAddress = sidecarDescriptorAddress,
            SidecarSlotAddress = sidecars?.SlotAddress,
            Placements = [.. space.Placed],
            Filters = filterFunclets.Numbers,
        };
    }

    private void AddExceptionGroup(
        StructuredMethod method,
        StructuredExceptionGroup group,
        IStaticDataAllocator allocator,
        Dictionary<StructuredExceptionGroupKey, ExceptionGroupMetadata> metadata,
        List<DataSegment> segments,
        FilterFuncletPlan filterFunclets)
    {
        if (group.Clauses.Any(clause =>
                clause.Kind == CilExceptionRegionKind.Filter))
        {
            AddFilteredGroup(
                method,
                group,
                allocator,
                metadata,
                segments,
                filterFunclets);
            return;
        }

        var catches = group.Clauses
            .Where(clause => clause.Kind == CilExceptionRegionKind.Catch)
            .Select(clause => clause.CatchTypeIdentity is { } identity
                ? types.GetObjectLayout(identity).TypeId.Value
                : types.GetObjectLayout(clause.CatchType!.Value).TypeId.Value)
            .ToArray();
        if (catches.Length == 0)
        {
            metadata.Add(exceptionGroupKeys.Create(method, group.Id), new(0, 0, false));
            return;
        }

        var bytes = new byte[catches.Length * sizeof(int)];
        for (var index = 0; index < catches.Length; index++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(
                bytes.AsSpan(index * sizeof(int), sizeof(int)),
                catches[index]);
        }
        metadata.Add(exceptionGroupKeys.Create(method, group.Id),
            new(PlaceClauses(method, group, bytes, allocator, segments), catches.Length, false));
    }

    private void AddFilteredGroup(
        StructuredMethod method,
        StructuredExceptionGroup group,
        IStaticDataAllocator allocator,
        Dictionary<StructuredExceptionGroupKey, ExceptionGroupMetadata> metadata,
        List<DataSegment> segments,
        FilterFuncletPlan filterFunclets)
    {
        var bytes = new byte[group.Clauses.Length * 3 * sizeof(int)];
        for (var index = 0; index < group.Clauses.Length; index++)
        {
            var clause = group.Clauses[index];
            var entry = index * 3 * sizeof(int);
            switch (clause.Kind)
            {
                case CilExceptionRegionKind.Catch:
                    BinaryPrimitives.WriteInt32LittleEndian(
                        bytes.AsSpan(entry + sizeof(int), sizeof(int)),
                        clause.CatchTypeIdentity is { } identity
                            ? types.GetObjectLayout(identity).TypeId.Value
                            : types.GetObjectLayout(clause.CatchType!.Value).TypeId.Value);
                    break;
                case CilExceptionRegionKind.Filter:
                    BinaryPrimitives.WriteInt32LittleEndian(
                        bytes.AsSpan(entry, sizeof(int)),
                        1);
                    BinaryPrimitives.WriteInt32LittleEndian(
                        bytes.AsSpan(entry + sizeof(int), sizeof(int)),
                        filterFunclets.Ids[new(exceptionGroupKeys.Create(method, group.Id), index)]);
                    break;
                default:
                    throw UnsupportedExceptionShape(
                        method,
                        "a filtered exception group may contain only filters and catches");
            }
        }

        metadata.Add(exceptionGroupKeys.Create(method, group.Id), new(
            PlaceClauses(method, group, bytes, allocator, segments),
            unchecked((int)(0x80000000u | (uint)group.Clauses.Length)),
            true));
    }

    // A group whose clauses an edit changed gets a table of its own: code that runs may still read the one before.
    private static int PlaceClauses(StructuredMethod method, StructuredExceptionGroup group, byte[] bytes, IStaticDataAllocator allocator,
        List<DataSegment> segments)
    {
        var address = allocator.Allocate(new(StaticDataKind.ExceptionClauses, string.Create(CultureInfo.InvariantCulture,
            $"{method.Header.MethodInstance?.CanonicalName ?? method.Header.Method.Key.ToString()}#{group.Id}:{Convert.ToHexString(bytes)}")), bytes.Length, sizeof(int));
        segments.Add(new(address, [.. bytes]));
        return address;
    }

    private static int ReserveWord(StaticDataKind kind, string name, IStaticDataAllocator allocator, List<DataSegment> segments)
    {
        var address = allocator.Allocate(new(kind, name), sizeof(int), sizeof(int));
        segments.Add(new(address, [0, 0, 0, 0]));
        return address;
    }

    private static CompilerException UnsupportedExceptionShape(
        StructuredMethod method,
        string message) => new(new CompilerDiagnostic(
            DiagnosticCode.UnsupportedCil,
            message,
            method.Header.Method.Name));

    private static int Align4(int value) => checked((value + 3) & ~3);
}
