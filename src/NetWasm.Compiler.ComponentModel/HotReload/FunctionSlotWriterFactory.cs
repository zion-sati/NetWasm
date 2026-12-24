// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.HotReload;

public static class FunctionSlotWriterFactory
{
    public static IFunctionSlotWriter Create() =>
        new FunctionSlotWriter(new FunctionSlotPlanner(), new SlottedCallRewriter(), new SlotForwarderWriter());
}
