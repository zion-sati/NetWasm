// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface ILookedUpMemberObstacleFinder
{
    // Why the running program may have another answer to a lookup of a member by its name than the edited one, or null.
    string? Find(EarlyCutoffRequest request, KeptCompilation kept, ProgramMetadataServices metadata);
}
