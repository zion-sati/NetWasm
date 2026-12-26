// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Pipeline.Keeping;

internal sealed class KeptCompileDropper(IUnitKeptCompileRemover compiles, ILogger<KeptCompileDropper> logger) : IKeptCompileDropper
{
    private static readonly Action<ILogger, string, Exception?> LogDropped = LoggerMessage.Define<string>(
        LogLevel.Warning,
        new EventId((int)DiagnosticCode.CompileNotKept, "NW1030"),
        "The next build compiles the whole program again, because this one could not be kept for it: {Reason}. The output of this build is complete.");

    private readonly IUnitKeptCompileRemover _compiles = compiles ?? throw new ArgumentNullException(nameof(compiles));
    private readonly ILogger<KeptCompileDropper> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public void Drop(string directory, string reason)
    {
        _compiles.Remove(directory);
        LogDropped(_logger, reason, null);
    }
}
