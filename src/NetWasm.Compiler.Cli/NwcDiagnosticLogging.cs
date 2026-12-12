// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Text;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Cli;

internal static class NwcDiagnosticLogging
{
    // Logs a failure as an error whose event names its diagnostic id, which nwc's
    // console writes as "error NW1234: message".
    public static void Report(this ILogger logger, CompilerDiagnostic diagnostic) => logger.Log(
        LogLevel.Error,
        new EventId((int)diagnostic.Code, diagnostic.Id),
        diagnostic.ToString()[(diagnostic.Id.Length + 2)..],
        null,
        static (text, _) => text);

    // Logs a thrown failure's diagnostic. A compiler defect (NW1011) is a bug in nwc, so the lines after its error
    // carry the defect's cause, the stack it was thrown from and their native frames, as an unhandled failure's
    // diagnostic carries its stack: a defect that does not come back on a rerun is still diagnosable from the build
    // that met it.
    public static void Report(this ILogger logger, CompilerException exception, INativeFrameReader frames)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentNullException.ThrowIfNull(frames);
        logger.Report(exception.Diagnostic);
        if (exception.Diagnostic.Code == DiagnosticCode.CompilerInvariant && Stack(exception, frames) is { Length: > 0 } stack)
        {
            logger.Log(LogLevel.Information, default, stack, null, static (text, _) => text);
        }
    }

    // The lines Exception.ToString writes after its first, which repeats the error's message, then the native frames.
    private static string Stack(CompilerException exception, INativeFrameReader frames)
    {
        var text = new StringBuilder();
        if (exception.InnerException is { } cause)
        {
            text.Append(" ---> ").AppendLine(cause.ToString()).AppendLine("   --- End of inner exception stack trace ---");
        }
        return text.Append(exception.StackTrace).ToString().TrimEnd() + NativeFrameText.Describe(exception, frames);
    }
}
