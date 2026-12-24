// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface ILaneRootExcluder
{
    // Lanes and arguments read in place are no roots: a lane holds its value only where nothing can collect (the lanes'
    // whitelist), and an argument used only in the entry block before anything could collect is dead after it. Neither
    // has storage a publication could read a reference field through. Nor has an evaluation-stack value that is still in
    // lanes or parameters: its position's local holds whatever it last held. Nothing collects before its taker does
    // except on the way to a handler, which finds no stack.
    MethodRootMap Exclude(MethodRootMap roots, StructuredMethod method, StructLanePlan lanes, FieldArgumentPlan arguments);
}
