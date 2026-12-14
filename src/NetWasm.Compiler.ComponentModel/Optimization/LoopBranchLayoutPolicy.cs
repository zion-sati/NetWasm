// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

public enum LoopBranchLayoutPolicy
{
    Disabled,
    // After the last wasm-opt pass, each conditional exit from a loop goes through an if arm only it enters, and a
    // loop whose body ends in a two-armed if copies its back-edge test into both arms (WasmLoopBranchLayout), so an
    // iteration's forward branches fall through and its back edge is its only taken jump.
    FallThrough,
}
