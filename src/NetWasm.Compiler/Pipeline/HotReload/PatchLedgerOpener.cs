// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class PatchLedgerOpener : IPatchLedgerOpener
{
    public PatchLedger? Open(CompilerOptions options, int stringTypeId, int staticDataEnd)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.HotReloadAssemblies.IsEmpty || options.VerifyCompiledUnits
            ? null
            : new(staticDataEnd - PatchReserve.HotReload.DataBytes, staticDataEnd, stringTypeId);
    }
}
