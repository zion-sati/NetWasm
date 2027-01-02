// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.TypeReach;

internal interface ITypeEntityReader
{
    // The metadata entities the type names as its base, as its interfaces and in its methods' code, each once.
    IReadOnlyCollection<EntityHandle> Read(ManagedAssembly assembly, TypeDefinitionHandle type);
}
