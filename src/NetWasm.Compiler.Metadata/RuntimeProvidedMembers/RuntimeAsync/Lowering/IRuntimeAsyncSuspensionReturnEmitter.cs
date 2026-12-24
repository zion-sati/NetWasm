// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncSuspensionReturnEmitter
{
    // How a suspension returns: the suspended call's result, with the caller's contexts put back, then `leave`.
    ImmutableArray<CilBodyElement> Emit(RuntimeAsyncMethod method, RuntimeAsyncLocals locals, CilBodyElement leave);
}
