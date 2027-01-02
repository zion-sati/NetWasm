// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

public interface IWasmLinearMemoryReader
{
    // The module's memory, imported or its own, or null when it has none or more than one.
    WasmLinearMemory? Read(byte[] coreModule);
}
