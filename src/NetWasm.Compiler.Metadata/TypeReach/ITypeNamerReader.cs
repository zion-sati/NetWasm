// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;

namespace NetWasm.Compiler.Metadata.TypeReach;

internal interface ITypeNamerReader
{
    // The assembly's types that name a type, by the type they name.
    ILookup<NamedType, NamedType> Read(ManagedAssembly assembly);
}
