// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DelegateAdapter;

internal interface IDelegateAdapterPlanReader
{
    // The plan of the adapter factory the request calls; a missing plan, or one that contradicts the runtime factory's
    // signature, is a runtime contract error.
    ObjectArrayDelegateAdapterPlan Read(RuntimeIntrinsicEmissionRequest request);
}
