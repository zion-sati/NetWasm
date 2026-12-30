// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.FastEdits.Projects;

/// <summary>What a build finds because it looks for it, and not because a project names it.</summary>
/// <param name="Found">What is there and counts.</param>
/// <param name="Missing">What would count if it were there.</param>
internal sealed record SearchedFiles(ImmutableArray<string> Found, ImmutableArray<string> Missing);
