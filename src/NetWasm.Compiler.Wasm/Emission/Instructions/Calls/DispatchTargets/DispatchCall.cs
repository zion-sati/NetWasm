// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

// A call being dispatched: its request, the local holding its checked receiver, and, for a value type returned through
// a buffer, that buffer's offset in the value frame (0 when the call returns none or leaves its result in lanes).
internal sealed record DispatchCall(CallEmissionRequest Request, int ReceiverLocal, bool ReturnsValue, int ReturnOffset);
