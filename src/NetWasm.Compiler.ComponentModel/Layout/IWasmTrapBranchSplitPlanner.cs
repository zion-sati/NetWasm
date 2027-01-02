// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.Layout;

// The edits that split one body's joined trap branches, in body order.
public interface IWasmTrapBranchSplitPlanner
{
    IReadOnlyList<WasmBodyEdit> Plan(byte[] coreModule, IReadOnlyList<WasmBodyInstruction> instructions);
}

// A change of a body at an offset in its module: the bytes from there that go, and the bytes that take their place.
public readonly record struct WasmBodyEdit(int Offset, int Removed, byte[] Inserted);
