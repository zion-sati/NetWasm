// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Analysis;

internal interface IRuntimeTypeFactsClosurePlannerFactory
{
    IRuntimeTypeFactsClosurePlanner Create(MetadataCompilationSnapshot snapshot, ProgramMetadataServices metadata);
}
