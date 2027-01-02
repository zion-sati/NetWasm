// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface IBlockValueConnector
{
    // Adds what crosses between the blocks of a body, once each was walked.
    void Connect(ValueWalk walk);
}
