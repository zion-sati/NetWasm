// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal static class ControlTransfers
{
    // Whether control goes on to the next instruction after this one.
    public static bool FallsThrough(CilInstruction instruction) =>
        instruction.Operation is not (CilOperation.Branch or CilOperation.Leave or CilOperation.Return or CilOperation.Throw or
            CilOperation.Rethrow or CilOperation.EndFinally or CilOperation.EndFilter);
}
