// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Cli.Artifacts;

// A symbols sidecar to write: where, and what.
internal sealed record CompilerSymbolSidecar(string Path, SymbolSidecarArtifact Artifact);

// The symbols sidecars the options ask for; null for one they do not.
internal sealed record CompilerSymbolSidecars(CompilerSymbolSidecar? Type, CompilerSymbolSidecar? Method);
