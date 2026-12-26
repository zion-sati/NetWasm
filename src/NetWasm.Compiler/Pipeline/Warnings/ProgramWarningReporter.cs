// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Pipeline.Warnings;

internal sealed class ProgramWarningReporter(ILogger<ProgramWarningReporter> logger) : IProgramWarningReporter
{
    private readonly ILogger<ProgramWarningReporter> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public void Report(ImmutableArray<ProgramWarning> warnings)
    {
        foreach (var warning in warnings)
            _logger.Log(LogLevel.Warning, new EventId((int)warning.Code, warning.Id), warning, null, static (told, _) => told.Text);
    }
}
