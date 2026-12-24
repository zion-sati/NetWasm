// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal interface IDispatchCallSiteReader
{
    // The dispatch planned for the call; a call that cannot dispatch, or has no plan, is a compiler error.
    DispatchCallSiteModel Read(InstructionEmissionRequest request);
}
