// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncSitePlanner
{
    // The method's awaits, with their locals and what their suspensions keep.
    RuntimeAsyncSitePlan Plan(RuntimeAsyncMethod method, CilMethodBody body);
}
