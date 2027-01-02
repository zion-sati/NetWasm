// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace NetWasm.Hosting.Generator.WasiTypes;

/// <summary>
/// A function between the host and an app that serves an interface, by its WIT name: one the host calls, or one of a class
/// the host gives the app.
/// </summary>
internal sealed record ServedWasiImport(string Name)
{
    /// <summary>Whether the host has it, and the app calls it.</summary>
    public bool IsGiven { get; init; }

    /// <summary>The interface whose classes the host gives the function after its parameters, or null for none.</summary>
    public string? ClassesOf { get; init; }

    /// <summary>Whether a stream the host gives it has all of its data already.</summary>
    public bool GetsWholeStreams { get; init; }
}
