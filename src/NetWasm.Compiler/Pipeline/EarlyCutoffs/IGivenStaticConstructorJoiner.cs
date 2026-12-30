// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IGivenStaticConstructorJoiner
{
    // The compile with the static constructors that this edit gives classes of the program among those of the edits.
    KeptCompilation Join(KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata);
}
