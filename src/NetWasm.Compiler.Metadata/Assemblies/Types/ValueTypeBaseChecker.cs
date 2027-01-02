// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.TypeNames;

namespace NetWasm.Compiler.Metadata.Assemblies.Types;

internal sealed class ValueTypeBaseChecker : IValueTypeBaseChecker
{
    public bool Check(MetadataReader reader, EntityHandle baseType)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return SystemBaseType.Is(reader, baseType, "ValueType", "Enum");
    }
}
