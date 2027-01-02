// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.TypeReach;

internal interface ITypeReachChecker
{
    // Whether the entry assembly names one of the types, itself or through the types it names.
    bool Reaches(MetadataCompilationSnapshot snapshot, IEnumerable<(ManagedAssembly Assembly, TypeDefinitionHandle Type)> types);
}
