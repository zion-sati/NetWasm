// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The last compile's symbols sidecars named as the current sources name its methods' lines, and
/// the build ID taken again over those names, as a full compile takes it. A line that moved, with
/// the symbols numbered alike, changes no code: only the method-symbols sidecar, the build ID it
/// shares with the type-symbols sidecar, and the module's copy of the ID in its sidecar
/// descriptor. There is no build ID change when every name is the last compile's.
/// </summary>
internal sealed record SymbolRenaming(KeptCompilationFacts Facts, BuildIdChange? BuildId)
{
    public static SymbolRenaming None(KeptCompilationFacts facts) => new(facts, null);
}

/// <summary>The last compile's build ID and the one that takes its place, as their UTF-16 bytes.</summary>
internal sealed record BuildIdChange(byte[] From, byte[] To);
