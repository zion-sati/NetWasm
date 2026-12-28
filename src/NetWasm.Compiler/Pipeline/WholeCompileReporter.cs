// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Extensions.Logging;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline;

internal sealed class WholeCompileReporter(ILogger<WholeCompileReporter> logger) : IWholeCompileReporter
{
    private static readonly Action<ILogger, string, Exception?> LogReason = LoggerMessage.Define<string>(LogLevel.Information,
        new EventId(4010, "WholeCompile"), "NetWasm: Compiling the whole application for this edit: {Reason}.");

    private readonly ILogger<WholeCompileReporter> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public void Report(CompilerOptions options, CompilationInputs last, EarlyCutoffEmission declined)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(last);
        ArgumentNullException.ThrowIfNull(declined);
        // Another build has no edits, and the first one no build before it.
        if (options.HotReloadAssemblies.Length != 0 && !last.Assemblies.IsEmpty) LogReason(_logger, declined.WholeCompileReason, null);
    }
}
