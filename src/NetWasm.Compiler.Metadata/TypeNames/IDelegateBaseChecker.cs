// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.TypeNames;

// Checks whether a type definition's base type is System.MulticastDelegate, by name.
internal interface IDelegateBaseChecker
{
    bool Check(MetadataReader reader, EntityHandle baseType);
}
