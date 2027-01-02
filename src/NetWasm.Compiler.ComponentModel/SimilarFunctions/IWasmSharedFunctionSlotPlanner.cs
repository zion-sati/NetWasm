// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public interface IWasmSharedFunctionSlotPlanner
{
    WasmSharedFunctionSlots Plan(IReadOnlyList<WasmSharedFunction> functions, uint firstSlot);
}
