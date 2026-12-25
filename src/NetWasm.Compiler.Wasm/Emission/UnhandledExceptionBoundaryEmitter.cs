// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission;

// Ends the call into the program with an exception that leaves the body, the way the module does that: it reports the
// exception, or it traps when it has no reporter.
internal sealed class UnhandledExceptionBoundaryEmitter(
    IRuntimeImportResolver runtimeImports,
    IManagedTerminalExceptionBoundaryEmitter reports,
    IManagedTerminalTrapBoundaryEmitter traps) : IUnhandledExceptionBoundaryEmitter
{
    private readonly IRuntimeImportResolver _runtimeImports =
        runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));
    private readonly IManagedTerminalExceptionBoundaryEmitter _reports =
        reports ?? throw new ArgumentNullException(nameof(reports));
    private readonly IManagedTerminalTrapBoundaryEmitter _traps = traps ?? throw new ArgumentNullException(nameof(traps));

    public void Emit(IWasmInstructionWriter code, UnhandledExceptionBoundary boundary, Action emitBody)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(boundary);
        ArgumentNullException.ThrowIfNull(emitBody);
        var imports = boundary.RuntimeImports;
        if (!imports.IncludeTerminalExceptionReporter)
        {
            _traps.Emit(
                code,
                boundary.ResultType,
                boundary.ResultLocal,
                emitBody,
                imports.Includes(RuntimeImportSymbol.ReportUnhandledException)
                    ? _runtimeImports.Resolve(RuntimeImportSymbol.ReportUnhandledException, imports)
                    : null);
            return;
        }

        var first = boundary.FirstLocal;
        // A command's host ends the process when it is told, so every boundary of its module tells it.
        var tellsHost = imports.IncludeTerminalExceptionRaise &&
            (boundary.WithinProgram || !imports.HasJavaScriptHost);
        _reports.Emit(
            code,
            exceptionLocal: first,
            rootFrameLocal: first + 1,
            typeIdLocal: first + 2,
            messageLocal: first + 3,
            messageLengthLocal: first + 4,
            stackTraceLocal: first + 5,
            stackTraceLengthLocal: first + 6,
            boundary.ResultType,
            boundary.ResultLocal,
            _runtimeImports.Resolve(RuntimeImportSymbol.ManagedTerminalExceptionReport, imports),
            tellsHost ? _runtimeImports.Resolve(RuntimeImportSymbol.ManagedTerminalExceptionRaise, imports) : null,
            emitBody,
            boundary.ExceptionObserver);
    }
}
