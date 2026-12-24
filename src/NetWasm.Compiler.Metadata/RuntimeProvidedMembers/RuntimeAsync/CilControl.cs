// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

// What the CIL operations do to control.
internal static class CilControl
{
    // Whether control may go on from an instruction of the operation to the one after it.
    internal static bool FallsThrough(CilOperation operation) => operation is not (CilOperation.Branch or CilOperation.Leave or
        CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow or CilOperation.EndFinally or CilOperation.EndFilter);
}
