// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IChangedMemberReader
{
    // The types that the edit added, took away or brought back, and the members of the program's other types.
    IEnumerable<ChangedMember> Read(EarlyCutoffRequest request, ProgramMetadataServices metadata);
}
