// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Layout;

public sealed class ManagedLayoutSnapshot :
    ITargetLayout,
    IRuntimeObjectLayout,
    ITypeDescriptorSource,
    IEnumMetadataSource,
    IStructMarshallingSource,
    IUninitializedObjectSource
{
    public const int Wasm32ArrayLengthOffset = 4;
    // The native stack takes the memory below, all of it (the runtime pack's nativeStackSizeBytes): native code that
    // overflows it computes an address below 0 and traps, where a stack above the data would overwrite the data.
    // No data is then in the first KiB either, so wasm-opt may fold constant address adds into load and store offsets
    // (--low-memory-unused; 1024 is Binaryen's LowMemoryBound). Where a folded address is in the stack's last KiB and
    // its base is below 0, the access traps instead.
    internal const int StaticDataStart = 65_536;

    internal ManagedLayoutSnapshot(
        ManagedTypeLayouts types,
        ManagedStaticData staticData)
    {
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(staticData);
        TypeLayouts = types;
        StaticData = staticData;
        Target = types.Target;
        StringTypeId = GetTypeId("System.String");
        TypeTypeId = GetTypeId(RuntimeTypeObjects.ClassName);
    }

    internal ManagedTypeLayouts TypeLayouts { get; }
    internal ManagedStaticData StaticData { get; }
    public WasmTargetLayout Target { get; }
    public int StringTypeId { get; }
    public int TypeTypeId { get; }
    public int StaticDataEnd => StaticData.EndAddress;
    public int StringLengthOffset => Target.ObjectHeaderSize;
    public int StringDataOffset => WasmTargetLayout.Align(
        StringLengthOffset + WasmTargetLayout.SemanticLengthSize,
        sizeof(int));
    public int ArrayLengthOffset => Target.ObjectHeaderSize;
    public int ArrayDataPointerOffset => WasmTargetLayout.Align(
        ArrayLengthOffset + WasmTargetLayout.SemanticLengthSize,
        Target.AddressSize);
    public int ArrayElementTypeIdOffset => ArrayDataPointerOffset + Target.AddressSize;
    // Span<T> and ReadOnlySpan<T> hold a reference to their first element, then their length.
    public const int SpanReferenceOffset = 0;
    public int SpanLengthOffset => Target.AddressSize;
    public int DelegateTargetOffset => TypeLayouts.DelegateTargetOffset;
    public int DelegateMethodIdOffset => TypeLayouts.DelegateMethodIdOffset;
    public int DelegateInvocationListOffset => TypeLayouts.DelegateInvocationListOffset;
    public int DelegateInvocationCountOffset => TypeLayouts.DelegateInvocationCountOffset;
    public ImmutableArray<DataSegment> DataSegments => StaticData.Segments;
    public ImmutableArray<TypeDescriptorLayout> TypeDescriptors =>
        StaticData.TypeDescriptors;
    public ImmutableArray<ConstructedTypeDescriptorLayout> ConstructedTypeDescriptors =>
        StaticData.ConstructedTypeDescriptors;
    public ImmutableArray<ValueTypeDescriptorLayout> ValueTypeDescriptors =>
        StaticData.ValueTypeDescriptors;
    public ImmutableArray<MetadataTypeDescriptorLayout> MetadataTypeDescriptors =>
        StaticData.MetadataTypeDescriptors;
    // The number of each type, by its canonical name.
    internal ImmutableDictionary<string, TypeNumber> TypeNumbers => TypeLayouts.ObjectIdentities.Concat(TypeLayouts.ConstructedObjects)
        .Select(static type => KeyValuePair.Create(type.Key.CanonicalName, new TypeNumber(type.Value.TypeId.Value, type.Value.LastSubtypeId.Value)))
        .Concat(MetadataTypeDescriptors.Select(static type => KeyValuePair.Create(type.Type.CanonicalName, new TypeNumber(type.TypeId.Value, type.TypeId.Value))))
        .ToImmutableDictionary(StringComparer.Ordinal);
    /// <summary>The types runtime setup registers: their IDs start at 1, and a type may have a descriptor of two kinds.</summary>
    public int RegisteredTypeCount => TypeDescriptors.Select(descriptor => descriptor.TypeId.Value)
        .Concat(ConstructedTypeDescriptors.Select(descriptor => descriptor.TypeId.Value))
        .Concat(ValueTypeDescriptors.Select(descriptor => descriptor.TypeId.Value))
        .Concat(MetadataTypeDescriptors.Select(descriptor => descriptor.TypeId.Value))
        .DefaultIfEmpty(0)
        .Max();
    // The type IDs the runtime sets up room for, zero included; none for just the registered ones.
    internal int? TypeCapacity => StaticData.TypeCapacity;
    public ImmutableArray<EnumMetadataLayout> EnumMetadata => StaticData.EnumMetadata;
    public ImmutableArray<StructMarshallingLayout> StructMarshalling => StaticData.StructMarshalling;
    public ImmutableArray<CliTypeIdentity> UninitializedObjectTypes => StaticData.UninitializedObjectTypes;
    public ImmutableArray<int> StaticRootAddresses => StaticData.StaticRootAddresses;
    public IReadOnlyDictionary<EntityKey, ObjectLayout> ObjectLayouts =>
        TypeLayouts.Objects;
    public IReadOnlyDictionary<CliTypeIdentity, ValueLayout> ValueLayouts =>
        TypeLayouts.ValueLayoutState.Values;

    private int GetTypeId(string fullName) => TypeLayouts.ObjectsByName.TryGetValue(
        fullName,
        out var layout)
        ? layout.TypeId.Value
        : 0;
}
