// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Core.Numbering;

/// <summary>
/// A number this compile gave a type, an address, a table slot or a trace symbol. It moves when the program gains something
/// that is numbered before it. A compiled method is kept for the next compile, which gives it the numbers of the new program,
/// so code may hold such numbers but must not depend on what they are: an emitter writes one, adds an offset to it, or has
/// several ordered by the one class that learns their order. There is no operator that compares or computes with one.
/// Value is for the code that lays the program out, encodes instructions and keeps compiled methods.
/// </summary>
#pragma warning disable CA2231 // Without == an emitter cannot ask whether a number is some other one.
public readonly struct ProgramNumber : IEquatable<ProgramNumber>
#pragma warning restore CA2231
{
    public ProgramNumber(ProgramNumberKind kind, int value)
        : this(kind, value, 0)
    {
    }

    private ProgramNumber(ProgramNumberKind kind, int value, int offset)
    {
        Kind = kind;
        Value = value;
        Offset = offset;
    }

    public ProgramNumberKind Kind { get; }

    public int Value { get; }

    // Nothing has the number zero: it says that the program has none, which is no different in the next compile.
    public bool IsNone => Value == 0;

    // What the code adds to the number, as a field's offset to a structure's address.
    public int Offset { get; }

    public ProgramNumber Plus(int offset) => new(Kind, Value, checked(Offset + offset));

    public bool Equals(ProgramNumber other) => Kind == other.Kind && Value == other.Value && Offset == other.Offset;

    public override bool Equals(object? obj) => obj is ProgramNumber other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Kind, Value, Offset);

    public override string ToString() => Offset == 0 ? $"{Kind} {Value}" : $"{Kind} {Value} + {Offset}";
}
