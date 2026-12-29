// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IBuildIdReplacer
{
    // Writes the build ID into the module's sidecar descriptor, in the module itself, which is the edit's own. Nothing without a
    // change or when the last compile wrote no descriptor (a string of the program that reads like the ID is the program's own).
    // False when the ID is not at the descriptor's address, which the cutoff declines rather than guess.
    bool Replace(byte[] module, BuildIdChange? change, int? descriptorAddress);
}
