// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

public interface IHostArgumentWriter
{
    /// <summary>Writes an import's parameter names and the JavaScript values of its arguments.</summary>
    HostArguments Write(ImmutableArray<string> types);
}

/// <param name="Names">The Wasm parameters' names, in order.</param>
/// <param name="Values">The JavaScript values, separated by commas, and the helpers they call.</param>
public sealed record HostArguments(ImmutableArray<string> Names, HostExpression Values);
