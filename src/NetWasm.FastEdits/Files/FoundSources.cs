// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.FastEdits.Files;

/// <param name="Inputs">With what the C# compiler looks for beside a new file.</param>
internal sealed record FoundSources(ProjectSources Sources, ImmutableDictionary<string, FileState> Inputs);
