// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission;

internal interface IFrameAddressTracer
{
    // Where the method's addresses of its locals and arguments go.
    FrameAddressTrace Trace(StructuredMethod method);
}
