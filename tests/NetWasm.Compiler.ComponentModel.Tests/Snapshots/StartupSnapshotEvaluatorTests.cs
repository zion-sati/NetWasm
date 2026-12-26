// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Node;
using NetWasm.Compiler.ComponentModel.Snapshots;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests.Snapshots;

public sealed class StartupSnapshotEvaluatorTests
{
    private const string Growth = "  ...stopping since could not eval: grow memory\n";
    private const string Import = "  ...stopping since could not eval: call import: env.now\n";

    [Theory]
    [InlineData("wasm32", false, false, "cm32p2_startup_snapshot")]
    [InlineData("wasm32", false, true, "cm32p2_startup_snapshot")]
    [InlineData("wasm64", true, false, "cm64p2_startup_snapshot")]
    public void EvaluatesSetupInPlaceWithTheLinksFeatures(string width, bool keepNames, bool relaxedSimd, string setup)
    {
        var link = new Link(Wanted(setup), new Try(Snapshot));

        link.Evaluate(width, keepNames, relaxedSimd);

        Assert.Equal(Snapshot, link.Module);
        var (tool, arguments) = Assert.Single(link.Runs);
        Assert.Equal(BinaryenToolIds.WasmCtorEval, tool);
        string[] expected = ["merged.wasm", "--ctors=" + setup, "--enable-multimemory", "--enable-exception-handling",
            "--enable-reference-types", "--enable-multivalue", "--enable-bulk-memory", "--enable-nontrapping-float-to-int",
            "--enable-simd", .. relaxedSimd ? ["--enable-relaxed-simd"] : Array.Empty<string>(),
            .. width == "wasm64" ? ["--enable-memory64"] : Array.Empty<string>(),
            .. keepNames ? ["--debuginfo"] : Array.Empty<string>(), "--output", "merged.wasm"];
        Assert.Equal(expected, arguments);
    }

    // No export asks for a snapshot, among them the other address width's.
    [Fact]
    public void AModuleThatAsksForNoneIsUntouched()
    {
        var module = Wanted("cm64p2_startup_snapshot");
        var link = new Link(module);

        link.Evaluate("wasm32");

        Assert.Same(module, link.Module);
        Assert.Empty(link.Runs);
    }

    // Each try starts from the module as it was merged: 1 page, then 17, then 33.
    [Fact]
    public void SetupThatGrowsMemoryRunsAgainWithALargerOne()
    {
        var module = Wanted("cm32p2_startup_snapshot");
        var link = new Link(module, new Try(Partial, Growth), new Try(Partial, Growth), new Try(Snapshot));

        link.Evaluate("wasm32");

        Assert.Equal(Snapshot, link.Module);
        Assert.Equal([1, 17, 33], link.StartPages);
    }

    [Fact]
    public void SetupThatOutgrowsTheMemorysMaximumFailsTheBuild()
    {
        var link = new Link(Wanted("cm32p2_startup_snapshot", maximum: 20), new Try(Partial, Growth), new Try(Partial, Growth));

        var error = Assert.Throws<CompilerException>(() => link.Evaluate("wasm32"));

        Assert.Contains("(grow memory)", error.Diagnostic.Message);
        Assert.Equal(2, link.Runs.Count);
    }

    // The evaluator ends normally when setup reaches the host: the export that is still there tells.
    [Fact]
    public void SetupThatCallsTheHostFailsTheBuildAndNamesTheImport()
    {
        var link = new Link(Wanted("cm32p2_startup_snapshot"), new Try(Partial, Import));

        var error = Assert.Throws<CompilerException>(() => link.Evaluate("wasm32"));

        Assert.Equal(DiagnosticCode.ComponentContract, error.Diagnostic.Code);
        Assert.Contains("(call import: env.now)", error.Diagnostic.Message);
        Assert.Contains("NetWasmStartupSnapshot", error.Diagnostic.Message);
    }

    [Fact]
    public void AFailedEvaluatorFailsTheBuild()
    {
        var link = new Link(Wanted("cm32p2_startup_snapshot"), new Try(Partial, "", ExitCode: 1, Error: "bad\nmodule"));

        var error = Assert.Throws<CompilerException>(() => link.Evaluate("wasm32"));

        Assert.Equal(DiagnosticCode.ComponentToolchain, error.Diagnostic.Code);
        Assert.Contains("bad module", error.Diagnostic.Message);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var link = new Link(Snapshot);
        var (exports, memories, failures) = (new WasmFunctionExportFinder(), new WasmInitialMemoryEnlarger(), new StartupSnapshotFailureReader());

        Assert.Throws<ArgumentException>(() => link.Create().Evaluate(" ", ComponentTarget.Wasm32Wasi02, false, false));
        Assert.Throws<ArgumentNullException>(() => link.Create().Evaluate("merged.wasm", null!, false, false));
        Assert.Throws<ArgumentNullException>(() => new StartupSnapshotEvaluator(null!, link, link, exports, memories, failures));
        Assert.Throws<ArgumentNullException>(() => new StartupSnapshotEvaluator(link, null!, link, exports, memories, failures));
        Assert.Throws<ArgumentNullException>(() => new StartupSnapshotEvaluator(link, link, null!, exports, memories, failures));
        Assert.Throws<ArgumentNullException>(() => new StartupSnapshotEvaluator(link, link, link, null!, memories, failures));
        Assert.Throws<ArgumentNullException>(() => new StartupSnapshotEvaluator(link, link, link, exports, null!, failures));
        Assert.Throws<ArgumentNullException>(() => new StartupSnapshotEvaluator(link, link, link, exports, memories, null!));
    }

    private static byte[] Snapshot => SnapshotModules.Module(SnapshotModules.Exports("run"));

    // What the evaluator writes when it stops early: the module still exports setup.
    private static byte[] Partial => SnapshotModules.Module(
        SnapshotModules.Exports("run", "cm32p2_startup_snapshot", "cm64p2_startup_snapshot"));

    private static byte[] Wanted(string setup, byte? maximum = null) => SnapshotModules.Module(
        SnapshotModules.Section(SnapshotModules.MemorySection, maximum is { } pages ? [1, 1, 1, pages] : [1, 0, 1]),
        SnapshotModules.Exports("run", setup));

    private sealed record Try(byte[] Output, string Printed = "", int ExitCode = 0, string Error = "");

    // The merged module's file, and a wasm-ctor-eval that gives each try's result in turn.
    private sealed class Link(byte[] module, params Try[] tries) : IBinaryenToolRunner, IByteFileReader, IByteFileWriter
    {
        public byte[] Module { get; private set; } = module;
        public List<(string Tool, ImmutableArray<string> Arguments)> Runs { get; } = [];
        // The memory's minimum at each try: the module's first section after the header, past its count and flags.
        public List<int> StartPages { get; } = [];

        public StartupSnapshotEvaluator Create() => new(this, this, this, new WasmFunctionExportFinder(),
            new WasmInitialMemoryEnlarger(), new StartupSnapshotFailureReader());

        public void Evaluate(string width, bool keepNames = false, bool relaxedSimd = false) => Create().Evaluate("merged.wasm",
            width == "wasm64" ? ComponentTarget.Wasm64Wasi02 : ComponentTarget.Wasm32Wasi02, keepNames, relaxedSimd);

        public ToolResult Run(string toolId, ImmutableArray<string> arguments)
        {
            StartPages.Add(Module[12]);
            var result = tries[Runs.Count];
            Runs.Add((toolId, arguments));
            Module = result.Output;
            return new(result.ExitCode, result.Printed, result.Error);
        }

        public byte[] Read(string path)
        {
            Assert.Equal("merged.wasm", path);
            return Module;
        }

        public void Write(string path, byte[] content)
        {
            Assert.Equal("merged.wasm", path);
            Module = content;
        }
    }
}
