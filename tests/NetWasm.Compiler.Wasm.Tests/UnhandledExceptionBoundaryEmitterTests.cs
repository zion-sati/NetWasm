// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class UnhandledExceptionBoundaryEmitterTests
{
    private readonly RuntimeImportCatalog _imports = WasmRuntimeImports.CreateCatalog();
    private readonly Reports _reports = new();
    private readonly Traps _traps = new();

    // A command's host ends the process, so its module always tells it. A JavaScript host is told only of what the call
    // it made does not show.
    [Theory]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, true, true)]
    [InlineData(true, true, false, false)]
    [InlineData(false, false, true, true)]
    [InlineData(false, true, true, true)]
    [InlineData(false, false, false, false)]
    public void AModuleWithAReporterReports(bool javaScriptHost, bool withinProgram, bool canTell, bool tells)
    {
        var selection = new RuntimeImportSelection(
            WasmModuleProfile.ComponentCoreModule, IncludeTerminalExceptionReporter: true, IncludeTerminalExceptionRaise: canTell,
            HasJavaScriptHost: javaScriptHost);
        var ran = false;

        Emitter().Emit(new EmitterTestSupport.RecordingInstructionWriter(),
            new(selection, FirstLocal: 3, CliValueKind.I4, ResultLocal: 2, withinProgram, ExceptionObserver: 77), () => ran = true);

        Assert.True(ran);
        Assert.Equal([3, 4, 5, 6, 7, 8, 9], _reports.Locals);
        Assert.Equal(UnhandledExceptionBoundary.LocalKinds.Length, _reports.Locals.Length);
        Assert.Equal((CliValueKind.I4, 2), _reports.Result);
        Assert.Equal(_imports.Resolve(RuntimeImportSymbol.ManagedTerminalExceptionReport, selection), _reports.Report);
        Assert.Equal(
            tells ? _imports.Resolve(RuntimeImportSymbol.ManagedTerminalExceptionRaise, selection) : null, _reports.Raise);
        Assert.Equal(77, _reports.Observer);
        Assert.Null(_traps.Result);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AModuleWithoutAReporterTraps(bool hint)
    {
        var selection = new RuntimeImportSelection(
            WasmModuleProfile.ComponentCoreModule, IncludeTerminalExceptionReporter: false, IncludeUnhandledExceptionHint: hint);
        var ran = false;

        Emitter().Emit(new EmitterTestSupport.RecordingInstructionWriter(), new(selection, 3, CliValueKind.I8, 2, WithinProgram: true), () => ran = true);

        Assert.True(ran);
        Assert.Equal((CliValueKind.I8, 2), _traps.Result);
        Assert.Equal(hint ? _imports.Resolve(RuntimeImportSymbol.ReportUnhandledException, selection) : null, _traps.Hint);
        Assert.Empty(_reports.Locals);
    }

    [Fact]
    public void EveryPartIsRequired()
    {
        Assert.Throws<ArgumentNullException>("runtimeImports", () => new UnhandledExceptionBoundaryEmitter(null!, _reports, _traps));
        Assert.Throws<ArgumentNullException>("reports", () => new UnhandledExceptionBoundaryEmitter(_imports, null!, _traps));
        Assert.Throws<ArgumentNullException>("traps", () => new UnhandledExceptionBoundaryEmitter(_imports, _reports, null!));
        var code = new EmitterTestSupport.RecordingInstructionWriter();
        var boundary = new UnhandledExceptionBoundary(new(WasmModuleProfile.CoreApplication, true), 0, CliValueKind.Void, 0);
        Assert.Throws<ArgumentNullException>("code", () => { Emitter().Emit(null!, boundary, static () => { }); });
        Assert.Throws<ArgumentNullException>("boundary", () => { Emitter().Emit(code, null!, static () => { }); });
        Assert.Throws<ArgumentNullException>("emitBody", () => { Emitter().Emit(code, boundary, null!); });
    }

    private UnhandledExceptionBoundaryEmitter Emitter() => new(_imports, _reports, _traps);

    private sealed class Reports : IManagedTerminalExceptionBoundaryEmitter
    {
        public int[] Locals { get; private set; } = [];
        public (CliValueKind Type, int Local) Result { get; private set; }
        public int Report { get; private set; }
        public int? Raise { get; private set; }
        public int? Observer { get; private set; }

        public void Emit(IWasmInstructionWriter code, int exceptionLocal, int rootFrameLocal, int typeIdLocal, int messageLocal,
            int messageLengthLocal, int stackTraceLocal, int stackTraceLengthLocal, CliValueKind resultType, int resultLocal,
            int reportFunctionIndex, int? raiseFunctionIndex, Action emitBody, int? exceptionObserverFunctionIndex = null)
        {
            Locals = [exceptionLocal, rootFrameLocal, typeIdLocal, messageLocal, messageLengthLocal, stackTraceLocal, stackTraceLengthLocal];
            Result = (resultType, resultLocal);
            (Report, Raise, Observer) = (reportFunctionIndex, raiseFunctionIndex, exceptionObserverFunctionIndex);
            emitBody();
        }
    }

    private sealed class Traps : IManagedTerminalTrapBoundaryEmitter
    {
        public (CliValueKind Type, int Local)? Result { get; private set; }
        public int? Hint { get; private set; }

        public void Emit(IWasmInstructionWriter code, CliValueKind resultType, int resultLocal, Action emitBody,
            int? unhandledExceptionReporter = null)
        {
            Result = (resultType, resultLocal);
            Hint = unhandledExceptionReporter;
            emitBody();
        }
    }
}
