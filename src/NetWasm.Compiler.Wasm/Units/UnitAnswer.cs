// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// What a unit keeps to compare a query's answer by: a fingerprint of all but the program's numbers, and those numbers in the
/// order the answer holds them. An answer whose numbers alone moved still serves the unit, which gets the new ones.
/// </summary>
internal readonly struct UnitAnswer(UnitFingerprint fingerprint, ImmutableArray<ProgramNumber> numbers) : IEquatable<UnitAnswer>
{
    private readonly ImmutableArray<ProgramNumber> _numbers = numbers;

    public UnitFingerprint Fingerprint { get; } = fingerprint;

    public ImmutableArray<ProgramNumber> Numbers => _numbers.IsDefault ? [] : _numbers;

    public bool Equals(UnitAnswer other) => Fingerprint == other.Fingerprint && Numbers.AsSpan().SequenceEqual(other.Numbers.AsSpan());

    public override bool Equals(object? obj) => obj is UnitAnswer other && Equals(other);

    public override int GetHashCode() => Numbers.IsEmpty ? Fingerprint.GetHashCode() : HashCode.Combine(Fingerprint, Numbers[0], Numbers.Length);

    public static bool operator ==(UnitAnswer left, UnitAnswer right) => left.Equals(right);

    public static bool operator !=(UnitAnswer left, UnitAnswer right) => !left.Equals(right);
}
