// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>A recorded query as its segment holds it.</summary>
internal readonly ref struct UnitQuery(UnitQueryKind kind, ReadOnlySpan<char> key, UnitFingerprint answer,
    ReadOnlySpan<byte> value)
{
    public UnitQueryKind Kind { get; } = kind;
    public ReadOnlySpan<char> Key { get; } = key;
    public UnitFingerprint Answer { get; } = answer;
    // The answer as encoded (UnitAnswerCodec); empty when its kind keeps no value.
    public ReadOnlySpan<byte> Value { get; } = value;

    public UnitDependency ToDependency() => new(Kind, Key.ToString(), Answer)
    {
        Value = Value.IsEmpty ? null : new UnitEncodedValue(Value.ToArray()),
    };
}
