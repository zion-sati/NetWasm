// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.TypeReach;

internal interface INamedTypeReader
{
    // The type definitions the entity names: a type's own, a member's declaring type, and an instantiation's arguments.
    // A reference to a forwarded type names the type where it is defined.
    IReadOnlyCollection<NamedType> Read(ManagedAssembly assembly, EntityHandle entity);
}
