// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

public interface IHostArgumentLifter
{
    /// <summary>
    /// Writes the JavaScript value of an import's argument, or null for a type it does not lift.
    /// </summary>
    /// <param name="type">The interop type.</param>
    /// <param name="name">A name for the Wasm value, free to use with a suffix.</param>
    HostArgument? Lift(string type, string name);
}

/// <param name="Names">The names of the Wasm values the argument crosses as, in order.</param>
/// <param name="Value">Its JavaScript value.</param>
public sealed record HostArgument(ImmutableArray<string> Names, HostExpression Value);
