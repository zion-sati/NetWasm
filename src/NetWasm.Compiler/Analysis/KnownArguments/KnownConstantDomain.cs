// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface IKnownConstantDomain
{
    // Whether a parameter of the type holds the value, as ldarg pushes it, by the type's own definition: 0 or 1 for
    // bool; one of an enum's members, or for a [Flags] enum an OR of members. A parameter of any other type admits no
    // value, so it gets no constant copies.
    bool Admits(CliTypeIdentity parameterType, int value);

    // Whether a parameter of the type admits any value, so a constant passed to it can get a copy.
    bool Admits(CliTypeIdentity parameterType);
}

// What bounds constant copies. A copy folds its constant into others (`m + 1`) and passes them on, and the call
// specializer runs on copies after the fold, so the values a program reaches are not only the literals it holds; the
// values a type defines are finite. A value outside its parameter's domain (an undefined enum value, 2 for a bool, 300
// for a byte enum, which the parameter would truncate) is declined, never normalized.
internal sealed class KnownConstantDomain(ITypeDefinitionResolver typeDefinitions) : IKnownConstantDomain
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly ConcurrentDictionary<CliTypeIdentity, Domain> _domains = new();

    public bool Admits(CliTypeIdentity parameterType, int value)
    {
        ArgumentNullException.ThrowIfNull(parameterType);
        return _domains.GetOrAdd(parameterType, static (type, self) => self.Of(type), this).Admits(value);
    }

    public bool Admits(CliTypeIdentity parameterType)
    {
        ArgumentNullException.ThrowIfNull(parameterType);
        return !_domains.GetOrAdd(parameterType, static (type, self) => self.Of(type), this).IsEmpty;
    }

    private Domain Of(CliTypeIdentity type)
    {
        if (type.CanonicalName == "primitive:bool")
        {
            return Domain.Bool;
        }
        if (!type.IsValueType || type.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation))
        {
            return Domain.None;
        }
        var definition = _typeDefinitions.ResolveTypeIdentity(type);
        return definition.IsEnum && Pushed(definition.EnumUnderlyingType) is { } pushed
            ? new Domain([.. definition.EnumMembers.Select(member => pushed(member.RawValue))], definition.IsFlagsEnum)
            : Domain.None;
    }

    // How ldarg pushes a member's value, which metadata holds truncated to the underlying type's width: sign-extended
    // where the type is signed, zero-extended otherwise. A 64-bit enum's parameter is no int32, so it has none.
    private static Func<ulong, int>? Pushed(CliTypeIdentity underlying) => underlying.CanonicalName switch
    {
        "primitive:i1" => static raw => (sbyte)(byte)raw,
        "primitive:u1" => static raw => (byte)raw,
        "primitive:i2" => static raw => (short)(ushort)raw,
        "primitive:u2" or "primitive:char" => static raw => (ushort)raw,
        "primitive:i4" or "primitive:u4" => static raw => unchecked((int)(uint)raw),
        _ => null,
    };

    // The members' values; for flags, any value whose bits the members inside it cover exactly.
    private sealed class Domain(ImmutableArray<int> members, bool flags)
    {
        private readonly FrozenSet<int> _members = members.ToFrozenSet();

        internal static Domain None { get; } = new([], false);

        internal static Domain Bool { get; } = new([0, 1], false);

        // A [Flags] enum with no members still admits 0, the union of none.
        internal bool IsEmpty => !flags && members.IsEmpty;

        internal bool Admits(int value) =>
            flags ? members.Where(member => (member & ~value) == 0).Aggregate(0, static (union, member) => union | member) == value
                : _members.Contains(value);
    }
}
