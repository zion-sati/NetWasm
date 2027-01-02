// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IDeclaredAttributeTypeReader
{
    // The types of the attributes that the type, its base types and their properties declare.
    IEnumerable<CliTypeIdentity> Read(CliTypeIdentity type, MetadataCompilationSnapshot snapshot, ProgramMetadataServices metadata);
}
