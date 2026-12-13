// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

public interface IWasmCoreModuleCommutativeOperandOrderEditor
{
    // Orders the commutative operands of the core module at inputPath (IWasmCommutativeOperandOrder) and writes it to
    // outputPath; returns how many operations had theirs swapped.
    int Order(string inputPath, string outputPath);
}
