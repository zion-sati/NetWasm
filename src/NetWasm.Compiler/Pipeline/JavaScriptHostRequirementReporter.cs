// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline;

// Warns once for each reached method that needs a JavaScript host (MethodDefinitionModel.RequiresJavaScriptHost) in a
// program no JavaScript host runs: it throws PlatformNotSupportedException when called, as .NET's JavaScript interop does
// off the browser. A project that makes NW1023 an error (NetWasmJavaScriptInteropAsError) fails naming every one.
internal sealed class JavaScriptHostRequirementReporter(ILogger<JavaScriptHostRequirementReporter> logger)
    : IJavaScriptHostRequirementReporter
{
    private const string Advice = "Build with NetWasmRawWasm=true to run in a JavaScript host, or keep the call unreached";

    private static readonly Action<ILogger, string, Exception?> LogRequired =
        LoggerMessage.Define<string>(
            LogLevel.Warning,
            new EventId((int)DiagnosticCode.JavaScriptInteropWithoutHost, "NW1023"),
            "{Method} needs a JavaScript host, which this program does not have; calling it throws " +
            "PlatformNotSupportedException. " + Advice + ", or set NetWasmJavaScriptInteropAsError to make this an error.");

    public void Report(ReachableProgram program, ISymbolFormatter symbols, bool javaScriptHost, bool asError)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(symbols);
        if (javaScriptHost || !asError && !logger.IsEnabled(LogLevel.Warning))
            return;
        var required = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .Select(static body => body.Method.Definition)
            .Where(static method => method.RequiresJavaScriptHost)
            .DistinctBy(static method => method.Key)
            .Select(symbols.Format)
            .Order(StringComparer.Ordinal)
            .ToArray();
        if (required.Length == 0)
            return;
        if (asError)
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.JavaScriptInteropWithoutHost,
                $"the program reaches JavaScript interop, which needs a JavaScript host it does not have: " +
                $"{string.Join(", ", required)}. {Advice}.",
                required[0]));
        }
        foreach (var method in required)
            LogRequired(logger, method, null);
    }
}
