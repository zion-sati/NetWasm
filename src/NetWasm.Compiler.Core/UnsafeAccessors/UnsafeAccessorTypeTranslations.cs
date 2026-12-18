// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Core.UnsafeAccessors;

// An accessor's UnsafeAccessorTypeAttribute names by signature position: the return value at index 0, then
// each parameter. A position without the attribute, or past the last annotated one, is not translated.
public sealed class UnsafeAccessorTypeTranslations : IEquatable<UnsafeAccessorTypeTranslations>
{
    public UnsafeAccessorTypeTranslations(ImmutableArray<string?> names)
    {
        if (names.IsDefault) throw new ArgumentException("The translations need a name list.", nameof(names));
        Names = names;
    }

    public ImmutableArray<string?> Names { get; }

    public string? Return => Names.IsEmpty ? null : Names[0];

    public string? Parameter(int index) => index + 1 < Names.Length ? Names[index + 1] : null;

    // The translated parameters, by index, that metadata marks In (C#'s in and ref readonly): a byref there is not
    // copied back to the caller's location.
    public ImmutableArray<int> InParameters { get; init; } = [];

    public bool IsIn(int index) => InParameters.Contains(index);

    // The positions, in order, whose attribute holds no name the CLR can read, with why it cannot.
    public ImmutableArray<UnsafeAccessorUnreadableTypeName> UnreadableNames { get; init; } = [];

    // The number of positions that carry an attribute: one past the last named or unreadable one.
    public int PositionCount => UnreadableNames.IsEmpty
        ? Names.Length
        : Math.Max(Names.Length, UnreadableNames[^1].Position + 1);

    public bool Equals(UnsafeAccessorTypeTranslations? other) =>
        other is not null && Names.SequenceEqual(other.Names, StringComparer.Ordinal) &&
        InParameters.SequenceEqual(other.InParameters) && UnreadableNames.SequenceEqual(other.UnreadableNames);

    public override bool Equals(object? obj) => Equals(obj as UnsafeAccessorTypeTranslations);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var name in Names) hash.Add(name, StringComparer.Ordinal);
        foreach (var index in InParameters) hash.Add(index);
        foreach (var unreadable in UnreadableNames) hash.Add(unreadable);
        return hash.ToHashCode();
    }
}

// Why the CLR cannot read an UnsafeAccessorTypeAttribute's name (caparser.h, CustomAttributeParser): the blob lacks
// its prolog or a string, or its string is null (META_E_CA_INVALID_BLOB), or the string's length runs past the blob
// (COR_E_OVERFLOW).
public enum UnsafeAccessorTypeNameError
{
    InvalidBlob,
    Overflow,
}

public readonly record struct UnsafeAccessorUnreadableTypeName(int Position, UnsafeAccessorTypeNameError Error);
