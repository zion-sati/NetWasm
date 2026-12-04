// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline;

// Warns for each method instance the settled program's generic cycle cutoff did not compile: its body throws
// TypeLoadException when called, so the build says so first, as Native AOT's IL3054 does.
internal sealed class GenericRecursionReporter(ILogger<GenericRecursionReporter> logger) : IGenericRecursionReporter
{
    private static readonly Action<ILogger, string, Exception?> LogAborted =
        LoggerMessage.Define<string>(
            LogLevel.Warning,
            new EventId((int)DiagnosticCode.GenericRecursion, "NW1021"),
            "Generic expansion to '{Method}' was aborted due to generic recursion. An exception will be thrown at run " +
            "time if this code path is ever reached. Generic recursion also slows compilation and grows the output: " +
            "restructure the program around the source of the recursion.");

    public void Report(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (!logger.IsEnabled(LogLevel.Warning))
            return;
        var aborted = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .Select(static body => body.Body.GenericRecursion)
            .OfType<GenericRecursionCut>()
            .Select(static cut => cut.Method)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);
        foreach (var method in aborted)
        {
            LogAborted(logger, method, null);
        }
    }
}
