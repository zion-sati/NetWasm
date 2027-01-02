// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class StartupSnapshotExportAppenderTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, "cm32p2_startup_snapshot")]
    [InlineData(WasmTarget.Wasm64, "cm64p2_startup_snapshot")]
    public void ExportsTheSnapshotFunctionAsAnInternalBoundary(WasmTarget target, string name)
    {
        var type = WasmFunctionType.Create(CliValueKind.Void);
        WasmFunctionDefinition[] functions =
            [new("first", type, [0, 0x0b]), new("state", type, [0, 0x0b]), new("snapshot", type, [0, 0x0b])];
        List<WasmExport> exports = [new("visible", 21)];
        List<ManagedBoundaryPlanEntry> entries = [];
        var boundaries = new RecordingBoundaries();

        new StartupSnapshotExportAppender(boundaries).Append(exports, entries, functions, 7,
            TestRuntimeInitialization.Create(512) with { StartupSnapshotFunctionIndex = 9 }, target);

        Assert.Equal([new("visible", 21), new(name, 9)], exports);
        Assert.Same(boundaries.Entry, Assert.Single(entries));
        var request = Assert.Single(boundaries.Requests);
        Assert.Equal((7, 9, name, ManagedBoundaryKind.InternalRuntimeDispatch, false),
            (request.ImportedFunctionCount, request.FunctionIndex, request.ExportName, request.Kind, request.IsOutwardFacing));
        Assert.Same(functions, request.Functions);
    }

    [Fact]
    public void AModuleWithoutASnapshotGetsNoExport()
    {
        List<WasmExport> exports = [];
        List<ManagedBoundaryPlanEntry> entries = [];

        new StartupSnapshotExportAppender(new RecordingBoundaries()).Append(
            exports, entries, [], 7, TestRuntimeInitialization.Create(512), WasmTarget.Wasm32);

        Assert.Empty(exports);
        Assert.Empty(entries);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var appender = new StartupSnapshotExportAppender(new RecordingBoundaries());
        var plan = TestRuntimeInitialization.Create(512);

        Assert.Throws<ArgumentNullException>(() => new StartupSnapshotExportAppender(null!));
        Assert.Throws<ArgumentNullException>(() => appender.Append(null!, [], [], 0, plan, WasmTarget.Wasm32));
        Assert.Throws<ArgumentNullException>(() => appender.Append([], null!, [], 0, plan, WasmTarget.Wasm32));
        Assert.Throws<ArgumentNullException>(() => appender.Append([], [], null!, 0, plan, WasmTarget.Wasm32));
        Assert.Throws<ArgumentNullException>(() => appender.Append([], [], [], 0, null!, WasmTarget.Wasm32));
    }

    private sealed class RecordingBoundaries : IManagedBoundaryPlanBuilder
    {
        public List<ManagedBoundaryPlanBuildRequest> Requests { get; } = [];
        public ManagedBoundaryPlanEntry? Entry { get; private set; }

        public ManagedBoundaryPlanEntry Build(ManagedBoundaryPlanBuildRequest request)
        {
            Requests.Add(request);
            return Entry = new ManagedBoundaryPlanBuilder(new ManagedBoundaryFailurePolicy()).Build(request);
        }
    }
}
