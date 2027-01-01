// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DynamicArguments;

// A call through reflection gives a parameter a box of its own type, and a number also a box of any number type that widens to
// it, as upstream's RuntimeHelpers.CanPrimitiveWiden tells; an enum counts as its underlying type on both sides. Types the
// program has no boxes of are left out, so a program pays for the conversions it can use.
internal sealed class AcceptedArgumentTypeFinder(ITypeLayoutProvider typeLayouts, IEnumStorageResolver enumStorages) : IAcceptedArgumentTypeFinder
{
    private static readonly CliTypeIdentity s_char = Integer("char");
    private static readonly CliTypeIdentity s_sbyte = Integer("i1");
    private static readonly CliTypeIdentity s_byte = Integer("u1");
    private static readonly CliTypeIdentity s_short = Integer("i2");
    private static readonly CliTypeIdentity s_ushort = Integer("u2");
    private static readonly CliTypeIdentity s_int = Integer("i4");
    private static readonly CliTypeIdentity s_uint = Integer("u4");
    private static readonly CliTypeIdentity s_long = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity s_ulong = CliTypeIdentity.Primitive("u8", CliValueKind.I8);
    private static readonly CliTypeIdentity s_float = CliTypeIdentity.Primitive("f4", CliValueKind.F4);

    private static readonly FrozenDictionary<string, ImmutableArray<CliTypeIdentity>> s_narrower = new Dictionary<string, ImmutableArray<CliTypeIdentity>>
    {
        ["primitive:char"] = [s_byte, s_ushort],
        ["primitive:i2"] = [s_sbyte, s_byte],
        ["primitive:u2"] = [s_byte, s_char],
        ["primitive:i4"] = [s_sbyte, s_byte, s_char, s_short, s_ushort],
        ["primitive:u4"] = [s_byte, s_char, s_ushort],
        ["primitive:i8"] = [s_sbyte, s_byte, s_char, s_short, s_ushort, s_int, s_uint],
        ["primitive:u8"] = [s_byte, s_char, s_ushort, s_uint],
        ["primitive:f4"] = [s_sbyte, s_byte, s_char, s_short, s_ushort, s_int, s_uint, s_long, s_ulong],
        ["primitive:f8"] = [s_sbyte, s_byte, s_char, s_short, s_ushort, s_int, s_uint, s_long, s_ulong, s_float],
    }.ToFrozenDictionary();

    private readonly ITypeLayoutProvider _typeLayouts = typeLayouts ?? throw new ArgumentNullException(nameof(typeLayouts));
    private readonly IEnumStorageResolver _enumStorages = enumStorages ?? throw new ArgumentNullException(nameof(enumStorages));

    public ImmutableArray<AcceptedArgumentType> Find(CliTypeIdentity parameter)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        var enums = _enumStorages.Resolve();
        var stored = enums.FirstOrDefault(storage => storage.EnumType.Equals(parameter))?.UnderlyingType ?? parameter;
        var narrower = s_narrower.GetValueOrDefault(stored.CanonicalName, []);
        return
        [
            new(stored, [_typeLayouts.GetObjectLayout(parameter).TypeId, .. TypeIds(stored, enums)]),
            .. narrower.Select(type => new AcceptedArgumentType(type, [.. TypeIds(type, enums)])).Where(static type => !type.TypeIds.IsEmpty),
        ];
    }

    private IEnumerable<ProgramNumber> TypeIds(CliTypeIdentity stored, ImmutableArray<EnumStorage> enums)
    {
        var ofEnums = enums.Where(storage => storage.UnderlyingType.Equals(stored)).Select(static storage => storage.TypeId);
        return _typeLayouts.GetObjectLayout(stored, out var layout) ? ofEnums.Prepend(layout.TypeId) : ofEnums;
    }

    private static CliTypeIdentity Integer(string name) => CliTypeIdentity.Primitive(name, CliValueKind.I4);
}
