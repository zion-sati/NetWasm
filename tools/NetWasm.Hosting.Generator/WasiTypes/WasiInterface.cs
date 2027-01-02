// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Hosting.Generator.WasiTypes;

/// <summary>A WASI interface an app can serve, by its TypeScript name, with the functions between the app and the host.</summary>
internal sealed record WasiInterface(
    string Name,
    WitInterface Contract,
    ImmutableArray<WasiFunction> Functions)
{
    /// <summary>The functions of each resource, by the resource's id.</summary>
    public ImmutableDictionary<int, ImmutableArray<WasiFunction>> Resources { get; init; } =
        ImmutableDictionary<int, ImmutableArray<WasiFunction>>.Empty;
}

/// <summary>A function of the interface, or a method of its resource, by the name the app gives it.</summary>
internal sealed record WasiFunction(string Name, WitFunction Contract)
{
    /// <summary>Whether the host has it, and the app calls it.</summary>
    public bool IsGiven { get; init; }

    /// <summary>The TypeScript name of the interface whose classes it gets after its parameters, or null for none.</summary>
    public string? ClassesOf { get; init; }

    public bool IsMethod => Contract.Kind.Name.EndsWith("method", StringComparison.Ordinal);

    public bool IsConstructor => Contract.Kind.Name == "constructor";

    /// <summary>Whether a stream the host gives it has all of its data already.</summary>
    public bool GetsWholeStreams { get; init; }
}
