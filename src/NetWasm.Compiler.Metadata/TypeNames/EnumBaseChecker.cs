// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.TypeNames;

internal sealed class EnumBaseChecker : IEnumBaseChecker
{
    public bool Check(MetadataReader reader, EntityHandle baseType)
    {
        ArgumentNullException.ThrowIfNull(reader);
        // System.Enum is a top-level type: a nested type has no namespace.
        return SystemBaseType.Is(reader, baseType, "Enum");
    }
}
