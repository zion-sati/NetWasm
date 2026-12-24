// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.Layout;

// A body instruction by where it starts in the module, where the next one starts, and its opcode (a prefixed
// instruction's prefix).
public readonly record struct WasmBodyInstruction(int Offset, int Next, byte Opcode);

// A br_if that leaves a loop: its label and the value types it carries to its target.
public sealed record WasmLoopExit(uint Label, WasmValueType[] Carried);

// What IWasmLoopBodyWriter changes in one body, by the module offset of the instruction each change is at: the exits
// it writes as if arms, the copied back-edge tests it writes before an else or end, and the instructions from an
// offset up to another it leaves out.
public sealed record WasmLoopBodyPlan(
    Dictionary<int, WasmLoopExit> Exits,
    Dictionary<int, byte[]> Insertions,
    Dictionary<int, int> Removals,
    WasmLoopBranchLayoutCounts Counts);
