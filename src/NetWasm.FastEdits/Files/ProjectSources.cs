// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Files;

/// <summary>A project with the texts of its C# sources, and the states of the files that the texts are from.</summary>
/// <param name="States">By the paths that the project has.</param>
internal sealed record ProjectSources(LoadedProject Project, ImmutableDictionary<string, SourceState> States);
