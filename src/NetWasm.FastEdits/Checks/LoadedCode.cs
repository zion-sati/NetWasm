// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.FastEdits.Checks;

/// <summary>What code this process has.</summary>
/// <param name="Assemblies">The files of those that .NET loaded from one.</param>
/// <param name="Unknown">The names of those that came without a file, and not from this program's own loader.</param>
/// <param name="Modules">Every file whose code the system mapped, with the native ones.</param>
internal sealed record LoadedCode(ImmutableArray<string> Assemblies, ImmutableArray<string> Unknown, ImmutableArray<string> Modules);
