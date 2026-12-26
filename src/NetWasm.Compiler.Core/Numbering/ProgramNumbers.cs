// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.StaticData;

namespace NetWasm.Compiler.Core.Numbering;

/// <summary>
/// The numbers a running program knows its types and data by, for a compile whose program takes its place: what the running
/// one has keeps its number, and what is new gets one after them. None for a program that starts by itself.
/// </summary>
public sealed record ProgramNumbers
{
    public static ProgramNumbers None { get; } = new();

    // By the types' canonical names.
    public ImmutableDictionary<string, TypeNumber> Types { get; init; } = ImmutableDictionary<string, TypeNumber>.Empty;

    public ImmutableDictionary<StaticDataKey, StaticDataPlacement> StaticData { get; init; } =
        ImmutableDictionary<StaticDataKey, StaticDataPlacement>.Empty;

    // The address after the running program's data.
    public int? NextAddress { get; init; }

    // Where the running program walks its string literals.
    public StaticDataPlacement? StringLiterals { get; init; }

    // The end of the room for the data edits add; none for a program that starts by itself.
    public int? EndAddress { get; init; }

    // By the symbols the compiler names functions by.
    public ImmutableDictionary<string, int> Functions { get; init; } = ImmutableDictionary<string, int>.Empty;

    // The index after the running program's functions, and the end of the room in its table for those edits add; no end for a
    // program that starts by itself.
    public int NextFunction { get; init; }
    public int? EndFunction { get; init; }

    // The type IDs the running program's runtime has room for, zero included; none for a program that starts by itself, which
    // gets room for the spare ones beyond its own.
    public int? TypeCapacity { get; init; }
    public int SpareTypeIds { get; init; }

    // Whether an edit may join the program, now or after others have.
    public bool TakesEdits => TypeCapacity is not null || SpareTypeIds != 0;

    // The static fields the running program's collector has room to read, and the spare ones of a program that starts by itself.
    public int? StaticRootCapacity { get; init; }
    public int SpareStaticRoots { get; init; }

    // The addresses of the static fields its collector reads, which code that still runs may read after an edit.
    public ImmutableArray<int> StaticRoots { get; init; } = [];

    // The numbers of its exception filters, by their methods and bodies.
    public ImmutableDictionary<string, int> Filters { get; init; } = ImmutableDictionary<string, int>.Empty;

    // The assemblies the running program's types name, at their indices - 1.
    public ImmutableArray<AssemblyIdentity> Assemblies { get; init; } = [];

    // Its stack-trace symbols, where it has stack traces.
    public StackTraceNumbers? StackTraces { get; init; }

    // The bytes each kind of data gets beyond its size, for a later compile to write more in the same place.
    public ImmutableDictionary<StaticDataKind, int> Rooms { get; init; } = ImmutableDictionary<StaticDataKind, int>.Empty;
}
