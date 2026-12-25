// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

internal interface IMetadataUpdateHandlerFinder
{
    // What the program's MetadataUpdateHandlerAttributes have called after an edit, in the order of the calls.
    ImmutableArray<MethodDefinitionModel> Find(MetadataCompilationSnapshot metadata);
}
