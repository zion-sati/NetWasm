// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.Artifacts;

/// <summary>Where the last build or edit left its symbols sidecars. An edit does not write them again if it changes nothing of them.</summary>
/// <param name="Type">Null if the program has none, as for the methods.</param>
internal sealed record SymbolFilesInPlace(string? Type, string? Method);
