// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.TypeNames;

internal sealed class DelegateBaseChecker : IDelegateBaseChecker
{
    public bool Check(MetadataReader reader, EntityHandle baseType)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return SystemBaseType.Is(reader, baseType, "MulticastDelegate");
    }
}
