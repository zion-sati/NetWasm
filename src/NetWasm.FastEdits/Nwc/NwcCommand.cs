// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.FastEdits.Nwc;

/// <summary>How the last build ran nwc.</summary>
/// <param name="Arguments">Without those that differ from edit to edit.</param>
/// <param name="Environment">All variables that it gets: those of the build that change what it does. A note never holds their values.</param>
internal sealed record NwcCommand(string Program, ImmutableArray<string> Arguments, string Folder, ImmutableDictionary<string, string> Environment);
