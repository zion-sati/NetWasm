// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

internal sealed class StringDataBuilder(
    ITypeFinder typeFinder,
    ReachableProgram program,
    ManagedTypeLayouts types,
    WasmTargetLayout target,
    ManagedStaticDataBuildState state,
    IStaticDataAllocator allocator,
    IStringObjectEncoder encoder) : IStringDataBuilder
{
    private readonly ITypeFinder _typeFinder = typeFinder ??
        throw new ArgumentNullException(nameof(typeFinder));
    private readonly ReachableProgram _program = program ??
        throw new ArgumentNullException(nameof(program));
    private readonly ManagedTypeLayouts _types = types ??
        throw new ArgumentNullException(nameof(types));
    private readonly WasmTargetLayout _target = target ??
        throw new ArgumentNullException(nameof(target));
    private readonly ManagedStaticDataBuildState _state = state ??
        throw new ArgumentNullException(nameof(state));
    private readonly IStaticDataAllocator _allocator = allocator ?? throw new ArgumentNullException(nameof(allocator));
    private readonly IStringObjectEncoder _encoder = encoder ?? throw new ArgumentNullException(nameof(encoder));

    public void Build()
    {
        var values = _program.StringLiterals
            .Concat(_state.PendingEnumMetadata.Values
                .SelectMany(GetEnumStrings))
            .Concat(_program.StructMarshallingFieldNames
                ? _state.PendingStructMarshalling.SelectMany(pending => pending.Fields.Select(field => field.Name))
                : [])
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        if (values.Length == 0)
            return;

        var stringObject = GetObjectLayout(_typeFinder.FindType("System.String", "a string literal").Key);
        // The strings lie one after another, for String's table of interned strings to walk: in a program that takes the
        // place of a running one, those of that one's first compile.
        var first = 0;
        var end = 0;
        foreach (var value in values)
        {
            var bytes = _encoder.Encode(value, stringObject.TypeId.Value, _target);
            var address = _allocator.Allocate(new(StaticDataKind.StringLiteral, value), bytes.Length, _target.ObjectReferenceAlignment);
            first = end == 0 ? address : first;
            end = address + bytes.Length;
            _state.Strings.Add(value, new StringLayout(
                address,
                value.Length,
                _target.ObjectHeaderSize + sizeof(int)));
            _state.Segments.Add(new DataSegment(address, [.. bytes]));
        }
        var literals = _state.KeptStringLiterals ?? new(first, end - first);
        _state.StringLiteralsStart = literals.Address;
        _state.StringLiteralsEnd = literals.Address + literals.Size;
    }

    private static IEnumerable<string> GetEnumStrings(PendingEnumMetadata metadata)
    {
        if ((metadata.Payload & EnumMetadataPayload.Names) == 0)
            yield break;

        foreach (var member in metadata.Members)
            yield return member.Name;
    }

    private ObjectLayout GetObjectLayout(EntityKey type) =>
        _types.Objects.TryGetValue(type, out var layout)
            ? layout
            : throw Missing(type);

    private static CompilerException Missing(EntityKey type) => new(new CompilerDiagnostic(
        DiagnosticCode.RuntimeContract,
        $"object layout for '{type}' was not generated"));
}
