// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// Encodes recorded answers by query kind, so a later compile can answer a query again
/// without the compile that answered it (the early cutoff's replay). A kind it cannot encode
/// keeps no value, and a compile that would need that answer cannot replay.
/// </summary>
internal static class UnitAnswerCodec
{
    private const byte Format = 6;

    // The answer's encoding, or null for a kind that keeps no value. A site's caller is the
    // key's own ("caller@offset"), so it is written only when it is not.
    public static UnitEncodedAnswer? Encode(UnitQueryKind kind, string key, object? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        var caller = Caller(key);
        if (value is UnitEncodedValue encoded) return Split(kind, encoded.Bytes) with { Numbers = encoded.Numbers };
        if (value is null) return null;
        var writer = UnitModelWriter.Rent();
        try
        {
            return Encode(writer, kind, caller, value);
        }
        finally
        {
            UnitModelWriter.Return(writer);
        }
    }

    private static UnitEncodedAnswer? Encode(UnitModelWriter writer, UnitQueryKind kind, string? caller, object value)
    {
        writer.Byte(Format);
        // A site's answer ends in its target list or matching types, which many sites share; the
        // offset where that tail starts follows the format, so a segment can store each tail once
        // without decoding the answer (issue 229).
        var tail = 0;
        if (HasSharedTail(kind))
            writer.Int(0);
        switch (kind)
        {
            case UnitQueryKind.StaticDataEnd:
            case UnitQueryKind.StaticRootTable:
            case UnitQueryKind.MemberDescriptorOffsets:
                writer.Int((int)value);
                break;
            case UnitQueryKind.TypeTable:
            case UnitQueryKind.TypeObjectCache:
            case UnitQueryKind.MethodDescriptorAddress:
            case UnitQueryKind.FieldDescriptorAddress:
            case UnitQueryKind.ExceptionObject:
            case UnitQueryKind.StringTypeId:
            case UnitQueryKind.TypeTypeId:
                writer.Number((ProgramNumber)value);
                break;
            case UnitQueryKind.ObjectLayout:
            case UnitQueryKind.ObjectLayoutOfDefinition:
                Object(writer, (ObjectLayout)value);
                break;
            case UnitQueryKind.ObjectLayoutLookup:
                {
                    var lookup = (UnitLookup<ObjectLayout>)value;
                    writer.Bool(lookup.Found);
                    if (lookup.Found) Object(writer, lookup.Value);
                    break;
                }
            case UnitQueryKind.ValueLayout:
                {
                    var layout = (ValueLayout)value;
                    writer.Type(layout.Type);
                    writer.Int(layout.Size);
                    writer.Int(layout.Alignment);
                    writer.Ints(layout.ReferenceOffsets);
                    writer.Ints(layout.ByReferenceOffsets);
                    break;
                }
            case UnitQueryKind.InstanceField:
            case UnitQueryKind.InstanceFieldOfDefinition:
                {
                    var layout = (FieldLayout)value;
                    writer.Int(layout.Offset);
                    writer.Int(layout.Size);
                    writer.Type(layout.Type);
                    break;
                }
            case UnitQueryKind.StaticField:
            case UnitQueryKind.StaticFieldOfDefinition:
                writer.Number(((StaticFieldLayout)value).Address);
                break;
            case UnitQueryKind.StringLayout:
                {
                    var layout = (StringLayout)value;
                    writer.Number(layout.Address);
                    writer.Int(layout.Length);
                    writer.Int(layout.DataOffset);
                    break;
                }
            case UnitQueryKind.DataSegments:
                {
                    var segments = (ImmutableArray<DataSegment>)value;
                    writer.Int(segments.Length);
                    foreach (var segment in segments)
                    {
                        writer.Int(segment.Address);
                        writer.Int(segment.Data.Length);
                        foreach (var data in segment.Data) writer.Byte(data);
                    }
                    break;
                }
            case UnitQueryKind.TypeObjectAddress:
                {
                    var lookup = (UnitLookup<ProgramNumber>)value;
                    writer.Bool(lookup.Found);
                    if (lookup.Found) writer.Number(lookup.Value);
                    else writer.Int(0);
                    break;
                }
            case UnitQueryKind.FunctionAddress:
            case UnitQueryKind.StackTraceDirectMethodId:
            case UnitQueryKind.StackTraceConstructedMethodId:
                {
                    var lookup = (UnitLookup<int>)value;
                    writer.Bool(lookup.Found);
                    if (lookup.Found) writer.Number(new(NumberKinds[kind], lookup.Value));
                    else writer.Int(0);
                    break;
                }
            case UnitQueryKind.Finalizable:
            case UnitQueryKind.AllocatingMethod:
            case UnitQueryKind.AllocatingConstructedMethod:
                writer.Bool((bool)value);
                break;
            case UnitQueryKind.StackTraceLocationSymbols:
                {
                    var lookup = (UnitLookup<ImmutableArray<StackTraceLocationSymbol>>)value;
                    writer.Bool(lookup.Found);
                    if (!lookup.Found) break;
                    writer.Int(lookup.Value.Length);
                    foreach (var symbol in lookup.Value)
                    {
                        writer.Int(symbol.Offset);
                        writer.Number(new(ProgramNumberKind.TracedLocation, symbol.SymbolId));
                    }
                    break;
                }
            case UnitQueryKind.StaticInitializerGuard:
                {
                    var lookup = (UnitLookup<StaticInitializerGuard>)value;
                    writer.Bool(lookup.Found);
                    if (!lookup.Found) break;
                    var guard = lookup.Value!;
                    writer.Number(guard.Address);
                    writer.Bool(guard.Direct is not null);
                    if (guard.Direct is { } direct) writer.Entity(direct);
                    // The function index is the recording compile's; a replay takes the last compile's from its plans.
                    writer.String(guard.Constructed);
                    break;
                }
            case UnitQueryKind.ExceptionMetadata:
                {
                    var lookup = (UnitLookup<ExceptionGroupMetadata>)value;
                    writer.Bool(lookup.Found);
                    if (!lookup.Found) break;
                    writer.Number(lookup.Value.Address);
                    writer.Int(lookup.Value.ClauseCount);
                    writer.Bool(lookup.Value.HasFilters);
                    break;
                }
            case UnitQueryKind.RootMap:
                {
                    var lookup = (UnitLookup<MethodRootMap>)value;
                    writer.Bool(lookup.Found);
                    if (lookup.Found) RootMap(writer, lookup.Value!);
                    break;
                }
            case UnitQueryKind.ManagedCallSite:
                Lookup(writer, (UnitLookup<ManagedCallSite>)value, (writer, site) =>
                {
                    Text(writer, site.Key.Caller.CanonicalName, caller);
                    writer.Int(site.Key.InstructionOffset);
                    writer.Byte((byte)site.Operation);
                    writer.Method(site.Target);
                    writer.Type(site.ConstrainedType);
                    Text(writer, site.TargetIdentity.CanonicalName, site.Target.CanonicalName);
                });
                break;
            case UnitQueryKind.DispatchCallSite:
                Lookup(writer, (UnitLookup<DispatchCallSiteModel>)value, (writer, site) =>
                {
                    Text(writer, site.Caller, caller);
                    writer.Int(site.IlOffset);
                    var declaration = writer.Length;
                    writer.Method(site.Declaration);
                    var declared = writer.Length;
                    // Whether the site calls the shared object dispatch body, which its emission follows.
                    writer.Bool(site.SharesObjectDispatch);
                    // Whether receiver flow alone decides its targets, so its emission keeps no unchecked fallback: a
                    // site decoded without it replayed with the fallback a compile under receiver flow left out.
                    writer.Bool(site.PreciseTargets);
                    // Whether the site calls its declaration's shared dispatch function however few its targets are.
                    writer.Bool(site.OpenReceivers);
                    // The receiver flow audit's receivers, message and failure method, which an audit build's emission
                    // checks the receiver with: a site decoded without them replayed with no check. An audited site
                    // carries all three (ReceiverFlowReportingClosureBuilder sets them together).
                    writer.Bool(!site.AuditedReceivers.IsDefault);
                    if (!site.AuditedReceivers.IsDefault)
                    {
                        writer.Types(site.AuditedReceivers);
                        writer.String(site.AuditMessage);
                        writer.Method(site.AuditFailure!);
                    }
                    tail = writer.Length;
                    DispatchTargets(writer, declaration, declared, site.Declaration, site.Targets);
                });
                break;
            case UnitQueryKind.TypeTestSite:
                Lookup(writer, (UnitLookup<TypeTestSiteModel>)value, (writer, site) =>
                {
                    Text(writer, site.Caller, caller);
                    writer.Int(site.IlOffset);
                    var target = writer.Length;
                    writer.Type(site.TargetType);
                    tail = writer.Length;
                    MatchingTypes(writer, target, tail, site.TargetType, site.MatchingTypes);
                });
                break;
            case UnitQueryKind.TypeTestRuns:
                Lookup(writer, (UnitLookup<TypeTestRuns>)value, static (writer, runs) =>
                {
                    writer.Int(runs.Matching.Length);
                    foreach (var run in runs.Matching)
                    {
                        writer.Bool(run.IsOneType);
                        NumberOfKind(writer, run.First);
                        NumberOfKind(writer, run.Last);
                    }
                    writer.Int(runs.Shared.Length);
                    foreach (var shared in runs.Shared) NumberOfKind(writer, shared);
                });
                break;
            case UnitQueryKind.ByRefEffects:
                Lookup(writer, (UnitLookup<ManagedByRefMethodEffects>)value, static (writer, effects) =>
                {
                    Set(writer, effects.WrittenArguments);
                    Set(writer, effects.EscapedArguments);
                    Set(writer, effects.ReturnedArgumentAliases);
                });
                break;
            case UnitQueryKind.TypeDescriptors:
                Array(writer, (ImmutableArray<TypeDescriptorLayout>)value, static (writer, descriptor) =>
                {
                    writer.Entity(descriptor.Type);
                    Descriptor(writer, descriptor.TypeId, descriptor.BaseTypeId, descriptor.ObjectSize,
                        descriptor.ReferenceOffsets, descriptor.Finalizer, descriptor.AssignableTypeIds,
                        descriptor.IsInterface);
                });
                break;
            case UnitQueryKind.ConstructedTypeDescriptors:
                Array(writer, (ImmutableArray<ConstructedTypeDescriptorLayout>)value, static (writer, descriptor) =>
                {
                    writer.Type(descriptor.Type);
                    Descriptor(writer, descriptor.TypeId, descriptor.BaseTypeId, descriptor.ObjectSize,
                        descriptor.ReferenceOffsets, descriptor.Finalizer, descriptor.AssignableTypeIds,
                        descriptor.IsInterface);
                });
                break;
            case UnitQueryKind.ValueTypeDescriptors:
                Array(writer, (ImmutableArray<ValueTypeDescriptorLayout>)value, static (writer, descriptor) =>
                {
                    writer.Type(descriptor.Type);
                    writer.Number(descriptor.TypeId);
                    writer.Int(descriptor.Size);
                    writer.Int(descriptor.BoxedPayloadOffset);
                    writer.Ints(descriptor.ReferenceOffsets);
                });
                break;
            case UnitQueryKind.MetadataTypeDescriptors:
                Array(writer, (ImmutableArray<MetadataTypeDescriptorLayout>)value, static (writer, descriptor) =>
                {
                    writer.Type(descriptor.Type);
                    writer.Number(descriptor.TypeId);
                });
                break;
            case UnitQueryKind.StructMarshalling:
                Array(writer, (ImmutableArray<StructMarshallingLayout>)value, static (writer, layout) =>
                {
                    writer.Type(layout.Type);
                    writer.Number(layout.TypeId);
                    writer.Number(layout.Address);
                    writer.Bool(layout.Constructor is not null);
                    if (layout.Constructor is { } constructor)
                        writer.Method(constructor);
                    writer.Int(layout.PayloadOffset);
                });
                break;
            case UnitQueryKind.UninitializedObjectTypes:
                Array(writer, (ImmutableArray<CliTypeIdentity>)value, static (writer, type) => writer.Type(type));
                break;
            case UnitQueryKind.EnumMetadata:
                Array(writer, (ImmutableArray<EnumMetadataLayout>)value, static (writer, layout) =>
                {
                    writer.Entity(layout.Type);
                    writer.Type(layout.EnumType);
                    writer.Number(layout.TypeId);
                    writer.Number(layout.Address);
                    writer.Type(layout.UnderlyingType);
                    writer.Bool(layout.IsFlags);
                    writer.Bool(layout.IsOpenDefinition);
                    writer.Int(layout.Members.Length);
                    foreach (var member in layout.Members)
                    {
                        writer.String(member.Name);
                        writer.Long((long)member.RawValue);
                        writer.Number(member.NameLayout.Address);
                        writer.Int(member.NameLayout.Length);
                        writer.Int(member.NameLayout.DataOffset);
                    }
                });
                break;
            case UnitQueryKind.CallableMethods:
                {
                    var methods = (IReadOnlyDictionary<string, MethodInstanceModel>)value;
                    writer.Int(methods.Count);
                    // In name order, as the answer's fingerprint reads them: the table's own order follows string
                    // hashes, which differ between processes.
                    foreach (var (name, method) in methods.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                    {
                        writer.String(name);
                        writer.Method(method);
                    }
                    break;
                }
            case UnitQueryKind.DelegateTypes:
                {
                    var types = (IReadOnlyList<CliTypeIdentity>)value;
                    writer.Int(types.Count);
                    foreach (var type in types) writer.Type(type);
                    break;
                }
            case UnitQueryKind.StructEquality:
            case UnitQueryKind.StructHashCode:
                {
                    var compared = (ImmutableArray<ValueTypeEqualityField>)value;
                    writer.Int(compared.Length);
                    foreach (var field in compared)
                    {
                        writer.Int(field.Offset);
                        writer.Type(field.Type);
                        writer.Bool(field.Method is not null);
                        if (field.Method is { } method) writer.Method(method);
                    }
                    break;
                }
            default:
                return null;
        }
        var head = writer.ToArray();
        if (tail != 0)
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(1), tail);
        return new UnitEncodedAnswer(head, writer.Shared) { Numbers = writer.Numbers, SharesTail = true };
    }

    // A type test site's matching types, encoded once for each array and target encoding. The planner gives every site
    // that tests one target the same array, and the target is the only type a site's answer writes before them, so equal
    // target bytes leave the writer's type table alike and the matching types encode alike after them. The key is the
    // bytes, not the target: two targets UnitTypeComparer takes as one (an instantiation over an enum with and without
    // its storage type) write different bytes, and keyed by the target, the site encoded first decided the tail of every
    // other, so a store's bytes changed with the order emission's workers encoded the sites in. Encoding them again for
    // each site took 12 s of the issue-253 SampleApp's emission CPU on four cores.
    private static readonly ConditionalWeakTable<CliTypeIdentity[], ConcurrentDictionary<byte[], byte[]>>
        s_matchingTypes = new();

    private static void MatchingTypes(UnitModelWriter writer, int target, int targeted, CliTypeIdentity targetType,
        ImmutableArray<CliTypeIdentity> matching)
    {
        var array = ImmutableCollectionsMarshal.AsArray(matching) ??
            throw new ArgumentException("A type test site names no matching types.", nameof(matching));
        var encoded = s_matchingTypes.GetValue(array, static _ => new(UnitTailComparer.Instance));
        var byTarget = encoded.GetAlternateLookup<ReadOnlySpan<byte>>();
        if (!byTarget.TryGetValue(writer.WrittenFrom(target)[..(targeted - target)], out var bytes))
        {
            var key = writer.WrittenFrom(target)[..(targeted - target)].ToArray();
            var alone = UnitModelWriter.Rent();
            try
            {
                alone.Type(targetType);
                var start = alone.Length;
                alone.Types(matching);
                bytes = encoded.GetOrAdd(key, alone.WrittenFrom(start).ToArray());
            }
            finally
            {
                UnitModelWriter.Return(alone);
            }
        }
        writer.EndWith(bytes);
    }

    // A dispatch site's targets, encoded once for each target array and declaration encoding. Every site of one slot
    // use (or one admitted receiver set) shares its array, and the declaration is the only thing a site's answer
    // writes types for before them, so equal declaration bytes leave the writer's type table alike and the targets
    // encode alike after them. Encoding them again for each site took 11 s of the issue-253 SampleApp's emission CPU on
    // four cores.
    private static readonly ConditionalWeakTable<DispatchTargetModel[], ConcurrentDictionary<byte[], byte[]>>
        s_dispatchTargets = new();

    private static void DispatchTargets(UnitModelWriter writer, int declaration, int declared,
        MethodInstanceModel declarationMethod, ImmutableArray<DispatchTargetModel> targets)
    {
        var array = ImmutableCollectionsMarshal.AsArray(targets) ??
            throw new ArgumentException("A dispatch site names no targets.", nameof(targets));
        var encoded = s_dispatchTargets.GetValue(array, static _ => new(UnitTailComparer.Instance));
        var byDeclaration = encoded.GetAlternateLookup<ReadOnlySpan<byte>>();
        if (!byDeclaration.TryGetValue(writer.WrittenFrom(declaration)[..(declared - declaration)], out var bytes))
        {
            var key = writer.WrittenFrom(declaration)[..(declared - declaration)].ToArray();
            var alone = UnitModelWriter.Rent();
            try
            {
                alone.Method(declarationMethod);
                var start = alone.Length;
                Targets(alone, targets);
                bytes = encoded.GetOrAdd(key, alone.WrittenFrom(start).ToArray());
            }
            finally
            {
                UnitModelWriter.Return(alone);
            }
        }
        writer.EndWith(bytes);
    }

    private static void Targets(UnitModelWriter writer, ImmutableArray<DispatchTargetModel> targets)
    {
        writer.Int(targets.Length);
        foreach (var target in targets)
        {
            writer.Type(target.ReceiverType);
            writer.Method(target.Method);
        }
    }

    // What the one number an answer of the kind holds is of.
    private static readonly FrozenDictionary<UnitQueryKind, ProgramNumberKind> NumberKinds = new Dictionary<UnitQueryKind, ProgramNumberKind>
    {
        [UnitQueryKind.TypeTable] = ProgramNumberKind.TypeTable,
        [UnitQueryKind.TypeObjectCache] = ProgramNumberKind.TypeObjectCache,
        [UnitQueryKind.MethodDescriptorAddress] = ProgramNumberKind.MethodDescriptor,
        [UnitQueryKind.FieldDescriptorAddress] = ProgramNumberKind.FieldDescriptor,
        [UnitQueryKind.ExceptionObject] = ProgramNumberKind.ExceptionObject,
        [UnitQueryKind.StringTypeId] = ProgramNumberKind.Type,
        [UnitQueryKind.TypeTypeId] = ProgramNumberKind.Type,
        [UnitQueryKind.FunctionAddress] = ProgramNumberKind.TableSlot,
        [UnitQueryKind.StackTraceDirectMethodId] = ProgramNumberKind.TracedMethod,
        [UnitQueryKind.StackTraceConstructedMethodId] = ProgramNumberKind.TracedMethod,
    }.ToFrozenDictionary();

    // Whether answers of the kind carry the offset of a tail many answers share.
    private static bool HasSharedTail(UnitQueryKind kind) =>
        kind is UnitQueryKind.DispatchCallSite or UnitQueryKind.TypeTestSite;

    private static UnitEncodedAnswer Split(UnitQueryKind kind, ReadOnlyMemory<byte> encoded) =>
        TailStart(kind, encoded.Span) is > 0 and var tail && tail < encoded.Length ? new(encoded[..tail], encoded[tail..]) : new(encoded, default);

    // Where an encoded answer's shared tail starts, or zero when it has none (a site the lookup
    // did not find, or a kind without one).
    public static int TailStart(UnitQueryKind kind, ReadOnlySpan<byte> encoded) =>
        HasSharedTail(kind) && encoded.Length >= 5
            ? System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(encoded[1..])
            : 0;

    // An answer as Encode wrote it, as the provider returned it.
    public static object Decode(UnitQueryKind kind, string key, ReadOnlySpan<byte> bytes, IMethodRepository methods,
        IFieldRepository fields)
    {
        ArgumentNullException.ThrowIfNull(key);
        var caller = Caller(key);
        var reader = new UnitModelReader(bytes.ToArray(), methods, fields);
        if (reader.Byte() != Format) throw new InvalidDataException("A unit answer is of another format.");
        if (HasSharedTail(kind))
            reader.Int();
        object value;
        switch (kind)
        {
            case UnitQueryKind.StaticDataEnd:
            case UnitQueryKind.StaticRootTable:
            case UnitQueryKind.MemberDescriptorOffsets:
                value = reader.Int();
                break;
            case UnitQueryKind.TypeTable:
            case UnitQueryKind.TypeObjectCache:
            case UnitQueryKind.MethodDescriptorAddress:
            case UnitQueryKind.FieldDescriptorAddress:
            case UnitQueryKind.ExceptionObject:
            case UnitQueryKind.StringTypeId:
            case UnitQueryKind.TypeTypeId:
                value = reader.Number(NumberKinds[kind]);
                break;
            case UnitQueryKind.ObjectLayout:
            case UnitQueryKind.ObjectLayoutOfDefinition:
                value = Object(reader);
                break;
            case UnitQueryKind.ObjectLayoutLookup:
                value = reader.Bool() ? new UnitLookup<ObjectLayout>(true, Object(reader)) : new UnitLookup<ObjectLayout>(false, default);
                break;
            case UnitQueryKind.ValueLayout:
                {
                    var type = reader.Type()!;
                    var size = reader.Int();
                    var alignment = reader.Int();
                    var references = reader.Ints();
                    value = new ValueLayout(type, size, alignment, references) { ByReferenceOffsets = reader.Ints() };
                    break;
                }
            case UnitQueryKind.InstanceField:
            case UnitQueryKind.InstanceFieldOfDefinition:
                {
                    var offset = reader.Int();
                    var size = reader.Int();
                    value = new FieldLayout(offset) { Size = size, Type = reader.Type() };
                    break;
                }
            case UnitQueryKind.StaticField:
            case UnitQueryKind.StaticFieldOfDefinition:
                value = new StaticFieldLayout(reader.Int());
                break;
            case UnitQueryKind.StringLayout:
                value = new StringLayout(reader.Int(), reader.Int(), reader.Int());
                break;
            case UnitQueryKind.DataSegments:
                {
                    var count = reader.Int();
                    var segments = ImmutableArray.CreateBuilder<DataSegment>(count);
                    for (var index = 0; index < count; index++)
                    {
                        var address = reader.Int();
                        var length = reader.Int();
                        var data = new byte[length];
                        for (var at = 0; at < length; at++) data[at] = reader.Byte();
                        segments.Add(new DataSegment(address, [.. data]));
                    }
                    value = segments.MoveToImmutable();
                    break;
                }
            case UnitQueryKind.TypeObjectAddress:
                {
                    var found = reader.Bool();
                    value = new UnitLookup<ProgramNumber>(found, new(ProgramNumberKind.TypeObject, reader.Int()));
                    break;
                }
            case UnitQueryKind.FunctionAddress:
            case UnitQueryKind.StackTraceDirectMethodId:
            case UnitQueryKind.StackTraceConstructedMethodId:
                {
                    var found = reader.Bool();
                    value = new UnitLookup<int>(found, reader.Int());
                    break;
                }
            case UnitQueryKind.Finalizable:
            case UnitQueryKind.AllocatingMethod:
            case UnitQueryKind.AllocatingConstructedMethod:
                value = reader.Bool();
                break;
            case UnitQueryKind.StackTraceLocationSymbols:
                {
                    if (!reader.Bool())
                    {
                        value = new UnitLookup<ImmutableArray<StackTraceLocationSymbol>>(false, default);
                        break;
                    }
                    var count = reader.Int();
                    var symbols = ImmutableArray.CreateBuilder<StackTraceLocationSymbol>(count);
                    for (var index = 0; index < count; index++) symbols.Add(new(reader.Int(), reader.Int()));
                    value = new UnitLookup<ImmutableArray<StackTraceLocationSymbol>>(true, symbols.MoveToImmutable());
                    break;
                }
            case UnitQueryKind.StaticInitializerGuard:
                {
                    if (!reader.Bool())
                    {
                        value = new UnitLookup<StaticInitializerGuard>(false, null);
                        break;
                    }
                    var address = reader.Int();
                    EntityKey? direct = reader.Bool() ? reader.Entity() : null;
                    var constructed = reader.String();
                    value = new UnitLookup<StaticInitializerGuard>(true, new(address, direct, constructed));
                    break;
                }
            case UnitQueryKind.ExceptionMetadata:
                value = reader.Bool()
                    ? new UnitLookup<ExceptionGroupMetadata>(true, new(reader.Int(), reader.Int(), reader.Bool()))
                    : new UnitLookup<ExceptionGroupMetadata>(false, default);
                break;
            case UnitQueryKind.RootMap:
                value = reader.Bool()
                    ? new UnitLookup<MethodRootMap>(true, RootMap(reader))
                    : new UnitLookup<MethodRootMap>(false, null);
                break;
            case UnitQueryKind.ManagedCallSite:
                value = Lookup(reader, reader =>
                {
                    var siteKey = new ManagedCallSiteKey(new ManagedMethodIdentity(Text(reader, caller)), reader.Int());
                    var operation = (ManagedCallOperation)reader.Byte();
                    var method = reader.Method();
                    var constrained = reader.Type();
                    var target = new ManagedMethodIdentity(Text(reader, method.CanonicalName));
                    return new ManagedCallSite(siteKey, operation, target, method, constrained);
                });
                break;
            case UnitQueryKind.DispatchCallSite:
                value = Lookup(reader, reader =>
                {
                    var siteCaller = Text(reader, caller);
                    var offset = reader.Int();
                    var declaration = reader.Method();
                    var shares = reader.Bool();
                    var precise = reader.Bool();
                    var open = reader.Bool();
                    var audited = reader.Bool() ? reader.Types() : default;
                    var message = audited.IsDefault ? null : reader.String();
                    var failure = audited.IsDefault ? null : reader.Method();
                    var count = reader.Int();
                    var targets = ImmutableArray.CreateBuilder<DispatchTargetModel>(count);
                    for (var index = 0; index < count; index++)
                    {
                        var receiver = reader.Type()!;
                        targets.Add(new(receiver, reader.Method()));
                    }
                    return new DispatchCallSiteModel(siteCaller, offset, declaration, targets.MoveToImmutable())
                    {
                        SharesObjectDispatch = shares,
                        PreciseTargets = precise,
                        OpenReceivers = open,
                        AuditedReceivers = audited,
                        AuditMessage = message,
                        AuditFailure = failure,
                    };
                });
                break;
            case UnitQueryKind.TypeTestSite:
                value = Lookup(reader, reader =>
                {
                    var siteCaller = Text(reader, caller);
                    var offset = reader.Int();
                    var target = reader.Type()!;
                    return new TypeTestSiteModel(siteCaller, offset, target, reader.Types());
                });
                break;
            case UnitQueryKind.TypeTestRuns:
                value = Lookup(reader, static reader =>
                {
                    var matching = ImmutableArray.CreateBuilder<TypeRun>();
                    for (var left = reader.Int(); left > 0; left--)
                    {
                        var isOneType = reader.Bool();
                        var first = NumberOfKind(reader);
                        matching.Add(new(first, NumberOfKind(reader), isOneType));
                    }
                    var shared = ImmutableArray.CreateBuilder<ProgramNumber>();
                    for (var left = reader.Int(); left > 0; left--) shared.Add(NumberOfKind(reader));
                    return new TypeTestRuns(matching.ToImmutable(), shared.ToImmutable());
                });
                break;
            case UnitQueryKind.ByRefEffects:
                value = Lookup(reader, static reader =>
                {
                    var written = Set(reader);
                    var escaped = Set(reader);
                    return new ManagedByRefMethodEffects(written, escaped, Set(reader));
                });
                break;
            case UnitQueryKind.TypeDescriptors:
                value = Array(reader, static reader =>
                {
                    var type = reader.Entity();
                    var (typeId, baseTypeId, size, references, finalizer) = Descriptor(reader);
                    return new TypeDescriptorLayout(type, typeId, baseTypeId, size, references, finalizer)
                    {
                        AssignableTypeIds = reader.Ints(),
                        IsInterface = reader.Bool(),
                    };
                });
                break;
            case UnitQueryKind.ConstructedTypeDescriptors:
                value = Array(reader, static reader =>
                {
                    var type = reader.Type()!;
                    var (typeId, baseTypeId, size, references, finalizer) = Descriptor(reader);
                    return new ConstructedTypeDescriptorLayout(type, typeId, baseTypeId, size, references, finalizer)
                    {
                        AssignableTypeIds = reader.Ints(),
                        IsInterface = reader.Bool(),
                    };
                });
                break;
            case UnitQueryKind.ValueTypeDescriptors:
                value = Array(reader, static reader => new ValueTypeDescriptorLayout(
                    reader.Type()!, reader.Int(), reader.Int(), reader.Int(), reader.Ints()));
                break;
            case UnitQueryKind.MetadataTypeDescriptors:
                value = Array(reader, static reader => new MetadataTypeDescriptorLayout(reader.Type()!, reader.Int()));
                break;
            case UnitQueryKind.StructMarshalling:
                value = Array(reader, static reader =>
                {
                    var layout = new StructMarshallingLayout(reader.Type()!, reader.Int(), reader.Int());
                    var constructor = reader.Bool() ? reader.Method() : null;
                    return layout with { Constructor = constructor, PayloadOffset = reader.Int() };
                });
                break;
            case UnitQueryKind.UninitializedObjectTypes:
                value = Array(reader, static reader => reader.Type()!);
                break;
            case UnitQueryKind.EnumMetadata:
                value = Array(reader, static reader =>
                {
                    var type = reader.Entity();
                    var enumType = reader.Type()!;
                    var typeId = reader.Int();
                    var address = reader.Int();
                    var underlying = reader.Type()!;
                    var isFlags = reader.Bool();
                    var isOpen = reader.Bool();
                    var count = reader.Int();
                    var members = ImmutableArray.CreateBuilder<EnumMetadataMemberLayout>(count);
                    for (var index = 0; index < count; index++)
                    {
                        var name = reader.String()!;
                        var raw = (ulong)reader.Long();
                        members.Add(new(name, raw, new StringLayout(reader.Int(), reader.Int(), reader.Int())));
                    }
                    return new EnumMetadataLayout(type, enumType, typeId, address, underlying, isFlags, isOpen,
                        members.MoveToImmutable());
                });
                break;
            case UnitQueryKind.CallableMethods:
                {
                    // In the order they were written: by name.
                    var count = reader.Int();
                    var callable = new Dictionary<string, MethodInstanceModel>(count, StringComparer.Ordinal);
                    for (var index = 0; index < count; index++)
                    {
                        var name = reader.String()!;
                        callable.Add(name, reader.Method());
                    }
                    value = callable;
                    break;
                }
            case UnitQueryKind.DelegateTypes:
                value = reader.Types().ToList();
                break;
            case UnitQueryKind.StructEquality:
            case UnitQueryKind.StructHashCode:
                {
                    var compared = ImmutableArray.CreateBuilder<ValueTypeEqualityField>();
                    for (var count = reader.Int(); count > 0; count--)
                    {
                        var offset = reader.Int();
                        var type = reader.Type()!;
                        compared.Add(new(offset, type) { Method = reader.Bool() ? reader.Method() : null });
                    }
                    value = compared.ToImmutable();
                    break;
                }
            default:
                throw new NotSupportedException($"Answers of kind {kind} are not kept.");
        }
        if (!reader.AtEnd) throw new InvalidDataException($"A unit answer of kind {kind} is longer than it reads.");
        return value;
    }

    // The caller a site query's key names: the text before its "@offset".
    private static string? Caller(string key) =>
        key.LastIndexOf('@') is var at and > 0 ? key[..at] : null;

    // A text that is usually a known one: a flag, and the text only when it differs.
    private static void Text(UnitModelWriter writer, string text, string? usual)
    {
        var same = string.Equals(text, usual, StringComparison.Ordinal);
        writer.Bool(same);
        if (!same) writer.String(text);
    }

    private static string Text(UnitModelReader reader, string? usual) =>
        reader.Bool()
            ? usual ?? throw new InvalidDataException("A unit answer refers to a text its key does not hold.")
            : reader.String() ?? throw new InvalidDataException("A unit answer's text is missing.");

    // A type's number or its last subtype's.
    private static void NumberOfKind(UnitModelWriter writer, ProgramNumber number)
    {
        writer.Byte((byte)number.Kind);
        writer.Number(number);
    }

    private static ProgramNumber NumberOfKind(UnitModelReader reader) => reader.Number((ProgramNumberKind)reader.Byte());

    private static void Lookup<T>(UnitModelWriter writer, UnitLookup<T> lookup, Action<UnitModelWriter, T> write)
    {
        writer.Bool(lookup.Found);
        if (lookup.Found) write(writer, lookup.Value!);
    }

    private static UnitLookup<T> Lookup<T>(UnitModelReader reader, Func<UnitModelReader, T> read) =>
        reader.Bool() ? new(true, read(reader)) : new(false, default);

    private static void Array<T>(UnitModelWriter writer, ImmutableArray<T> items, Action<UnitModelWriter, T> write)
    {
        writer.Int(items.Length);
        foreach (var item in items) write(writer, item);
    }

    private static ImmutableArray<T> Array<T>(UnitModelReader reader, Func<UnitModelReader, T> read)
    {
        var count = reader.Int();
        var items = ImmutableArray.CreateBuilder<T>(count);
        for (var index = 0; index < count; index++) items.Add(read(reader));
        return items.MoveToImmutable();
    }

    // A set's members in ascending order, so equal sets encode alike.
    private static void Set(UnitModelWriter writer, ImmutableHashSet<int> set)
    {
        writer.Int(set.Count);
        foreach (var member in set.Order()) writer.Int(member);
    }

    private static ImmutableHashSet<int> Set(UnitModelReader reader)
    {
        var count = reader.Int();
        var set = ImmutableHashSet.CreateBuilder<int>();
        for (var index = 0; index < count; index++) set.Add(reader.Int());
        return set.ToImmutable();
    }

    private static void Descriptor(UnitModelWriter writer, ProgramNumber typeId, int baseTypeId, int size,
        ImmutableArray<int> references, MethodInstanceModel? finalizer, ImmutableArray<int> assignable, bool isInterface)
    {
        writer.Number(typeId);
        writer.Int(baseTypeId);
        writer.Int(size);
        writer.Ints(references);
        writer.Bool(finalizer is not null);
        if (finalizer is not null) writer.Method(finalizer);
        writer.Ints(assignable);
        writer.Bool(isInterface);
    }

    private static (int TypeId, int BaseTypeId, int Size, ImmutableArray<int> References, MethodInstanceModel? Finalizer)
        Descriptor(UnitModelReader reader)
    {
        var typeId = reader.Int();
        var baseTypeId = reader.Int();
        var size = reader.Int();
        var references = reader.Ints();
        return (typeId, baseTypeId, size, references, reader.Bool() ? reader.Method() : null);
    }

    private static void Object(UnitModelWriter writer, ObjectLayout layout)
    {
        writer.Number(layout.TypeId);
        writer.Int(layout.Size);
        writer.Ints(layout.ReferenceOffsets);
        writer.Number(layout.LastSubtypeId);
    }

    private static ObjectLayout Object(UnitModelReader reader)
    {
        var typeId = reader.Int();
        var size = reader.Int();
        var references = reader.Ints();
        return new ObjectLayout(typeId, size, references) { LastSubtypeId = new(ProgramNumberKind.LastSubtype, reader.Int()) };
    }

    // A root map in its unit format, with its anchors' backing types written structurally.
    private static void RootMap(UnitModelWriter writer, MethodRootMap map)
    {
        writer.Entity(map.Method);
        writer.Bytes(UnitRootMapWriter.Write(map).AsSpan());
        writer.Int(map.AnchorPlan.Anchors.Length);
        foreach (var anchor in map.AnchorPlan.Anchors) writer.Type(anchor.BackingType);
    }

    private static MethodRootMap RootMap(UnitModelReader reader)
    {
        var method = reader.Entity();
        var format = reader.Bytes();
        var count = reader.Int();
        var types = new Dictionary<string, CliTypeIdentity>(count, StringComparer.Ordinal);
        for (var index = 0; index < count; index++)
        {
            var type = reader.Type()!;
            types[type.CanonicalName] = type;
        }
        return UnitRootMapReader.Read(format, method, name => types.GetValueOrDefault(name))
            ?? throw new InvalidDataException("A unit answer's root map names an unknown anchor type.");
    }
}
