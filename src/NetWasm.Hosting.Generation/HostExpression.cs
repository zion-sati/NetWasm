// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// A JavaScript function the generated module imports: the file of the hosting sources, or the URL of another one, that
/// exports it, and its name.
/// </summary>
public sealed record HostHelper(string Module, string Name)
{
    /// <summary>The function's name in the generated module, where it is not its own.</summary>
    public string? Alias { get; init; }

    /// <summary>Whether it finds something in the app's JavaScript modules, which the host then binds.</summary>
    public bool ReadsModules { get; init; }
}

/// <summary>A generated JavaScript expression and the helpers it calls.</summary>
public sealed record HostExpression(string Code, ImmutableArray<HostHelper> Helpers)
{
    public HostExpression(string code) : this(code, [])
    {
    }
}
