// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.HotReload;

public interface IFunctionSlotWriter
{
    /// <summary>The module with a table of its functions, through which every slotted function is called.</summary>
    byte[] Write(FunctionSlotRequest request);
}
