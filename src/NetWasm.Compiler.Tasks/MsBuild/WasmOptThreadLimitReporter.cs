// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Tasks.MsBuild;

// Says why a wasm-opt run has fewer threads than the machine's cores or NetWasmMaxCpuCount allow, and how to change it.
internal sealed class WasmOptThreadLimitReporter(ILogger logger) : IWasmOptThreadLimitReporter
{
    private static readonly Action<ILogger, int, int, Exception?> LogLimit = LoggerMessage.Define<int, int>(
        LogLevel.Information,
        new EventId(4011, "WasmOptThreadLimit"),
        "NetWasm: wasm-opt runs {Threads} of {UnlimitedThreads} threads, because the free memory may not be enough for " +
        "more. This takes longer and writes the same module. To choose the number yourself, set the environment variable " +
        "BINARYEN_CORES.");

    private readonly ILogger _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public void Report(int threads, int unlimitedThreads) => LogLimit(_logger, threads, unlimitedThreads, null);
}
