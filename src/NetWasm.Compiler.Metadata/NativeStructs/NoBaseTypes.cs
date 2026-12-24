// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// A stub passes no class through its native copy, so its layouts read no base type.
internal sealed class NoBaseTypes : IMetadataIdentityBaseTypeResolver
{
    public CliTypeIdentity? GetBaseType(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return null;
    }
}
