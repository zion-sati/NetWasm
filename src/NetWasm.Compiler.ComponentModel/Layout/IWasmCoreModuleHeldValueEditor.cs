// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

public interface IWasmCoreModuleHeldValueEditor
{
    // Keeps what the loops of the core module at inputPath store in locals (IWasmHeldValues) and writes the module to
    // outputPath; returns how many values they hold.
    int Hold(string inputPath, string outputPath, bool keepsTraps);
}
