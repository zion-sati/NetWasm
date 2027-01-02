// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>A recorded query as its segment holds it, with the numbers its answer has now.</summary>
internal readonly ref struct UnitQuery(UnitQueryKind kind, ReadOnlySpan<char> key, UnitFingerprint fingerprint,
    ReadOnlySpan<byte> value, ImmutableArray<UnitEncodedNumber> numbers)
{
    public UnitQueryKind Kind { get; } = kind;
    public ReadOnlySpan<char> Key { get; } = key;
    public UnitAnswer Answer { get; } = new(fingerprint, numbers.IsEmpty ? [] : [.. numbers.Select(static number => number.Number)]);
    // The answer as encoded (UnitAnswerCodec); empty when its kind keeps no value.
    public ReadOnlySpan<byte> Value { get; } = value;

    public UnitDependency ToDependency() => new(Kind, Key.ToString(), Answer)
    {
        Value = Value.IsEmpty ? null : new UnitEncodedValue(Value.ToArray(), numbers),
    };
}
