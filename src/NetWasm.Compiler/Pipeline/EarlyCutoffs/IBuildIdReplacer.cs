// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IBuildIdReplacer
{
    // The module with its sidecar descriptor's build ID replaced; the module itself without a change or when the last
    // compile wrote no descriptor (a string of the program that reads like the ID is the program's own); null when the
    // ID is not in the module exactly once, at the descriptor's address, which the cutoff declines rather than guess.
    byte[]? Replace(byte[] module, BuildIdChange? change, int? descriptorAddress);
}
