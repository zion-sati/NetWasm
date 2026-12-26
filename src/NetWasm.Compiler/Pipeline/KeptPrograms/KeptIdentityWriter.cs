// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptIdentityWriter : IKeptIdentityWriter
{
    public void Write(UnitQueryIdentities identities, KeptProgramWriter writer)
    {
        ArgumentNullException.ThrowIfNull(identities);
        ArgumentNullException.ThrowIfNull(writer);
        writer.Many(identities.Types.Values.ToArray(), writer.Type);
        writer.Many(identities.Fields.Values.ToArray(), writer.Field);
        writer.Many(identities.Methods.Values.ToArray(), writer.Method);
    }
}
