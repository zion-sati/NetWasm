// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli;

internal sealed class RestartReporter(IConsole console) : IRestartReporter
{
    private readonly IConsole _console = console ?? throw new ArgumentNullException(nameof(console));

    public void Report(ManagedModuleCompilation compilation)
    {
        ArgumentNullException.ThrowIfNull(compilation);
        if (compilation.RestartReason is { } reason) _console.WriteLine($"NetWasm: Hot reload starts the app again: {reason}.");
    }
}
