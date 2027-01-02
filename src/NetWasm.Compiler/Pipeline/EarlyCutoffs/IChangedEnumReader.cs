// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IChangedEnumReader
{
    // The enums that the app has and that the edit gives a member, takes one from or brings back.
    IReadOnlySet<EntityKey> Read(EarlyCutoffRequest request, ProgramMetadataServices metadata);
}
