// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IOrdinalOwnerFinder
{
    // The method an ordinal in a compiler-generated name counts to: one of the first type around the generated definition
    // that the source declares. Nil when no method's body uses the name.
    MethodDefinitionHandle Find(TypeDefinitionHandle type, int ordinal);
}
