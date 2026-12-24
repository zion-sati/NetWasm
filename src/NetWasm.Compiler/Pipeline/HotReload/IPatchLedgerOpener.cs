// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IPatchLedgerOpener
{
    // The ledger of a full compile whose edits may add to its module, or none. The module's static data ends after the
    // room it leaves them.
    PatchLedger? Open(CompilerOptions options, int stringTypeId, int staticDataEnd);
}
