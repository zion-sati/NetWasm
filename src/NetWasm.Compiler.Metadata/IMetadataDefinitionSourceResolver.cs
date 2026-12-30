// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

internal interface IMetadataDefinitionSourceResolver
{
    // The metadata of the file that has the definition: the assembly's, or for a type that an edit took away an older one of it.
    MetadataAssemblySnapshot Resolve(EntityKey definition);
}
