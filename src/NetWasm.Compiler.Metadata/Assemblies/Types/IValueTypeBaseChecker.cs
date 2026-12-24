// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Assemblies.Types;

// Checks whether a type definition's base type makes it a value type: System.ValueType or System.Enum, by name.
internal interface IValueTypeBaseChecker
{
    bool Check(MetadataReader reader, EntityHandle baseType);
}
