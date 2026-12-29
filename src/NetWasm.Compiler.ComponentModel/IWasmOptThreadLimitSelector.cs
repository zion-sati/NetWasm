// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel;

public interface IWasmOptThreadLimitSelector
{
    // The most threads wasm-opt may run on a module of this many bytes, or null to leave the choice to wasm-opt.
    int? SelectThreads(long moduleBytes);
}
