// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;

namespace NetWasm.Hosting.Deployment;

/// <summary>
/// A function the final artifact imports or exports. Its interface has the exact version its WIT package has; an export's has
/// none if the package has none, the world declares the interface in place, or the function is the world's own.
/// </summary>
public sealed record DeploymentFunction(
    string Interface,
    string Name,
    ImmutableArray<string> Parameters,
    ImmutableArray<string> Results);
