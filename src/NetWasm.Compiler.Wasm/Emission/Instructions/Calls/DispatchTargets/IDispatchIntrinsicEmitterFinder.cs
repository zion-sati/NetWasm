// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal interface IDispatchIntrinsicEmitterFinder
{
    // The emitter of a target method with its own code for a dispatched receiver, or null for one that is called.
    IDispatchIntrinsicEmitter? Find(EntityKey method);
}
