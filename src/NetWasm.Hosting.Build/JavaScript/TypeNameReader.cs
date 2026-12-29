// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>The function with which a host reads the type names its build publishes, and the hosting module that has it.</summary>
public sealed record TypeNameReader(string Function, string Module)
{
    /// <summary>For the exception types' names as JSON, which a host reads for a program that does not read them itself.</summary>
    public static TypeNameReader Json { get; } = new("readTypeNames", "type-name-reader.mjs");

    /// <summary>For the type-symbols sidecar, which a program may open itself.</summary>
    public static TypeNameReader Symbols { get; } = new("readTypeSymbols", "symbol-sidecar-reader.mjs");

    /// <summary>The reader for what a build publishes: json, symbols, or nothing.</summary>
    public static TypeNameReader? For(string published) => published switch
    {
        "" => null,
        "json" => Json,
        "symbols" => Symbols,
        _ => throw new InvalidTaskInputException($"Type names '{published}' must be json, symbols or empty."),
    };
}
