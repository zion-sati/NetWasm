// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IRemovedMemberObstacleFinder
{
    // A member that the edit removed and the running program may still show, as a clause for the build's output; null where there is none.
    string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata);
}
