// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline;

// Warns for each reached UnsafeAccessor whose shape .NET leaves undefined, where desktop reads or writes the wrong
// memory or crashes: it compiles to a body that throws PlatformNotSupportedException when called, so the build says
// so first. An accessor the program carries but never calls costs nothing and is not reported.
internal sealed class UndefinedUnsafeAccessorReporter(ILogger<UndefinedUnsafeAccessorReporter> logger)
    : IUndefinedUnsafeAccessorReporter
{
    private static readonly Action<ILogger, string, string, Exception?> LogUndefined =
        LoggerMessage.Define<string, string>(
            LogLevel.Warning,
            new EventId((int)DiagnosticCode.UndefinedUnsafeAccessor, "NW1025"),
            "UnsafeAccessor {Method} has no defined result on .NET: {Reason}. Calling it throws " +
            "PlatformNotSupportedException. Pass a class receiver by value, or reach a value type's field through " +
            "a ref receiver of the value type itself.");

    public void Report(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (!logger.IsEnabled(LogLevel.Warning))
            return;
        var undefined = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .Select(static body => body.Body.UndefinedAccessor)
            .OfType<UndefinedUnsafeAccessor>()
            .Distinct()
            .OrderBy(static accessor => accessor.Method, StringComparer.Ordinal);
        foreach (var accessor in undefined)
        {
            LogUndefined(logger, accessor.Method, accessor.Reason, null);
        }
    }
}
