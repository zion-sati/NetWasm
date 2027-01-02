// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel;

public interface IWasmOptThreadLimitReporter
{
    // The free memory may not be enough for more than this many of the threads wasm-opt would have run.
    void Report(int threads, int unlimitedThreads);
}
