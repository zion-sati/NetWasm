// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel;

public static class WasmOptToolRunnerFactory
{
    /// <summary>
    /// A runner for the native wasm-opt that gives it at most <paramref name="maximumThreads"/> threads, or one per
    /// core without a maximum, and fewer when memory is short, which it reports.
    /// </summary>
    public static IExternalToolRunner Create(
        IConfiguredExternalToolRunner tools,
        int? maximumThreads,
        IWasmOptThreadLimitReporter reporter) =>
        new ThreadLimitedToolRunner(tools, new WasmOptThreadLimitSelector(
            new AvailableMemoryReader(),
            Environment.ProcessorCount,
            maximumThreads,
            // Its name is written out for the test that compares each variable read with the list of a loaded compiler.
            Environment.GetEnvironmentVariable("BINARYEN_CORES"),
            reporter));
}
