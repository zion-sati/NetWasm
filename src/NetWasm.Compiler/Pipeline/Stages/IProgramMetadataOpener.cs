// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface IProgramMetadataOpener
{
    // The metadata of the compile's assemblies, which the lease keeps open, with their definitions as assigned, or by their
    // images when null.
    IMetadataCompilationLease Open(CompilerOptions options, IDefinitionAssigner? definitions);
}
