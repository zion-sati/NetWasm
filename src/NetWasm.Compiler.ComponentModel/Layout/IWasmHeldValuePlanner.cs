// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.Layout;

// Plans, for one function body, the edits that keep what its innermost loops store in locals.
public interface IWasmHeldValuePlanner
{
    // The locals the edits name start at firstLocal. With keepsTraps, no value takes a guarded load in front of its loop.
    WasmHeldValuePlan Plan(
        byte[] coreModule, IReadOnlyList<WasmBodyInstruction> instructions, uint firstLocal, WasmLinearMemory memory, bool keepsTraps);
}

// The edits in body order, the types of the locals they add, and how many values they hold.
public sealed record WasmHeldValuePlan(IReadOnlyList<WasmBodyEdit> Edits, IReadOnlyList<byte> Locals, int Held);
