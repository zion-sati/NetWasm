// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Debugging;
using NetWasm.Compiler.ComponentModel.Snapshots;
using NetWasm.Compiler.ComponentModel.Tests.Debugging;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.Compiler.ComponentModel.ManagedExecutables;

namespace NetWasm.Compiler.ComponentModel.Tests;

public sealed class ComponentWorkflowContractTests
{
    [Fact]
    public void CoreModuleLinkerDelegatesMergeExportAndOptimizationThroughContracts()
    {
        using var files = new ComponentModelTestFiles();
        var application = files.Create("application.wasm", 0);
        var runtime = files.Create("runtime.wasm", 0);
        var output = files.PathFor("component-core.wasm");
        var merge = new RecordingMergeRunner();
        var environment = new RecordingEnvironmentShim();
        var optimizer = new RecordingOptimizer();
        InvokeLink(
            AsLinker(new ComponentCoreModuleLinker(
                new ComponentCoreModuleInputValidator(new SystemFileExistence()),
                new ComponentCoreModuleWorkspaceFactory(new SystemFileDeleter()),
                new ComponentCoreModuleLinkExecution(
                    merge,
                    environment,
                    new RecordingHostShim(),
                    new RecordingManagedExecutableAdapter(),
                    new NoopSnapshots(),
                    optimizer, new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver())))),
            application,
            runtime,
            output,
            ComponentTarget.Wasm32Wasi03);

        // The merge takes the inputs as they are, with Oz's selections: the application keeps its
        // AggressiveInlining hints and the runtime does not.
        Assert.Equal(application, merge.Request!.ApplicationModulePath);
        Assert.Equal(runtime, merge.Request.RuntimeModulePath);
        Assert.Equal(output + ".sanitized.wasm", merge.Request.OutputPath);
        Assert.Equal(WasmInlineAnnotationSelection.Preserve, merge.Request.ApplicationInlineAnnotations);
        Assert.Equal(WasmInlineAnnotationSelection.SizeAware, merge.Request.RuntimeInlineAnnotations);
        Assert.Equal(output + ".sanitized.wasm", optimizer.InputPath);
        Assert.Equal(output, optimizer.OutputPath);
        Assert.Equal("cm32p2", merge.Request.Exports!.ComponentPrefix);
        Assert.Equal(1, environment.Writes);
    }

    [Fact]
    public void CoreModuleLinkerReportsToolFailureWithoutRunningLaterStages()
    {
        using var files = new ComponentModelTestFiles();
        var application = files.Create("application.wasm", 0);
        var runtime = files.Create("runtime.wasm", 0);
        var merge = new RecordingMergeRunner
        {
            Result = new ToolResult(1, string.Empty, "merge failed\n"),
        };
        var optimizer = new RecordingOptimizer();
        var exception = Assert.Throws<CompilerException>(() => InvokeLink(
            AsLinker(new ComponentCoreModuleLinker(
                new ComponentCoreModuleInputValidator(new SystemFileExistence()),
                new ComponentCoreModuleWorkspaceFactory(new SystemFileDeleter()),
                new ComponentCoreModuleLinkExecution(
                    merge,
                    new RecordingEnvironmentShim(),
                    new RecordingHostShim(),
                    new RecordingManagedExecutableAdapter(),
                    new NoopSnapshots(),
                    optimizer, new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver())))),
            application,
            runtime,
            files.PathFor("component-core.wasm"),
            ComponentTarget.Wasm32Wasi03));

        Assert.Equal(DiagnosticCode.ComponentToolchain, exception.Diagnostic.Code);
        Assert.Contains("merge failed", exception.Diagnostic.Message);
        Assert.Equal(0, optimizer.Calls);
    }

    [Fact]
    public void CoreModuleLinkerAddsManagedExecutableHostAndCommandAdapters()
    {
        using var files = new ComponentModelTestFiles();
        var application = files.Create("application.wasm", 0);
        var runtime = files.Create("runtime.wasm", 0);
        var output = files.PathFor("component-core.wasm");
        var merge = new RecordingMergeRunner();
        var host = new RecordingHostShim();
        var adapter = new RecordingManagedExecutableAdapter();
        var entryPoint = new ManagedExecutableEntryPointAbi(
            ManagedExecutableParameterShape.StringArray,
            ManagedExecutableReturnShape.ExitCode);
        var linker = AsLinker(new ComponentCoreModuleLinker(
            new ComponentCoreModuleInputValidator(new SystemFileExistence()),
            new ComponentCoreModuleWorkspaceFactory(new SystemFileDeleter()),
            new ComponentCoreModuleLinkExecution(
                merge,
                new RecordingEnvironmentShim(),
                host,
                adapter,
                new NoopSnapshots(),
                new RecordingOptimizer(), new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver()))));

        linker.Link(new(
            application,
            runtime,
            output,
            ComponentTarget.Wasm32Wasi03,
            entryPoint));

        Assert.Equal(1, host.Writes);
        Assert.Equal(1, adapter.Writes);
        Assert.Equal(entryPoint, adapter.Request!.EntryPoint);
        Assert.Equal(output + ".netwasm-host.wasm", merge.Request!.HostModulePath);
        Assert.Equal(
            output + ".managed-executable.wasm",
            merge.Request.ManagedExecutableAdapterModulePath);
    }

    [Fact]
    public void PackagerRunsMetadataCreationValidationAndPublishesOutput()
    {
        using var files = new ComponentModelTestFiles();
        var core = files.Create("core.wasm", 0);
        var wit = files.Create("contract.wit", 0);
        var output = files.PathFor("component.wasm");
        var tools = new RecordingWasmTools();
        var capability = new RecordingCapability();
        var linker = new RecordingCoreModuleLinker();
        InvokePackage(
            AsPackager(new ComponentPackager(
                new ComponentPackageInputValidator(
                    new SystemFileExistence(), new SystemDirectoryExistence()),
                new ComponentPackageWorkspaceFactory(
                    new SystemDirectoryCreator(), new SystemDirectoryDeleter()),
                new ComponentPackageExecution(
                    new ComponentPackageOperationRunner(tools),
                    linker,
                    new SystemFileMover(),
                    PlainCoreModuleImports.Validator(),
                    new RecordingDebugInformation()),
                capability)),
            new ComponentPackageRequest(
                core,
                wit,
                "application",
                output,
                ComponentTarget.Wasm32Wasi03));

        Assert.True(File.Exists(output));
        Assert.Equal(ComponentTarget.Wasm32Wasi03, capability.Target);
        Assert.Equal(
            ["component embed", "component new", "strip", "validate"],
            tools.Operations);
        Assert.Equal(0, linker.Calls);
    }

    [Fact]
    public void PackagerWritesTheLinkedCoreModuleItselfForAPlainCoreModule()
    {
        using var files = new ComponentModelTestFiles();
        var core = files.Create("core.wasm", 0);
        var runtime = files.Create("runtime.wasm", 0);
        var wit = files.Create("contract.wit", 0);
        var output = files.PathFor("plugin.wasm");
        var tools = new RecordingWasmTools();
        var linker = new RecordingCoreModuleLinker();
        var imports = new RecordingImportValidator();
        InvokePackage(
            AsPackager(new ComponentPackager(
                new ComponentPackageInputValidator(
                    new SystemFileExistence(), new SystemDirectoryExistence()),
                new ComponentPackageWorkspaceFactory(
                    new SystemDirectoryCreator(), new SystemDirectoryDeleter()),
                new ComponentPackageExecution(
                    new ComponentPackageOperationRunner(tools),
                    linker,
                    new SystemFileMover(),
                    imports,
                    new RecordingDebugInformation()),
                new RecordingCapability())),
            new ComponentPackageRequest(core, wit, null, output, ComponentTarget.Wasm32Wasi03, runtime)
            {
                PlainCoreModule = true,
            });

        Assert.True(File.Exists(output));
        Assert.Equal(1, linker.Calls);
        Assert.Equal(["strip", "validate"], tools.Operations);
        Assert.Equal(1, imports.Calls);
    }

    [Fact]
    public void PackagerLinksRuntimeBeforeEmbeddingWhenRequested()
    {
        using var files = new ComponentModelTestFiles();
        var core = files.Create("core.wasm", 0);
        var runtime = files.Create("runtime.wasm", 0);
        var wit = files.Create("contract.wit", 0);
        var output = files.PathFor("component.wasm");
        var linker = new RecordingCoreModuleLinker();
        InvokePackage(
            AsPackager(new ComponentPackager(
                new ComponentPackageInputValidator(
                    new SystemFileExistence(), new SystemDirectoryExistence()),
                new ComponentPackageWorkspaceFactory(
                    new SystemDirectoryCreator(), new SystemDirectoryDeleter()),
                new ComponentPackageExecution(
                    new ComponentPackageOperationRunner(new RecordingWasmTools()),
                    linker,
                    new SystemFileMover(),
                    PlainCoreModuleImports.Validator(),
                    new RecordingDebugInformation()),
                new RecordingCapability())),
            new ComponentPackageRequest(
                core,
                wit,
                null,
                output,
                ComponentTarget.Wasm32Wasi03,
                runtime)
            { OptimizationOverrides = new(ManagedInliningHints.Preserve) });

        Assert.True(File.Exists(output));
        Assert.Equal(1, linker.Calls);
        Assert.Equal(ManagedInliningHints.Preserve, linker.Request!.OptimizationOverrides!.ManagedInliningHints);
    }

    // With debug information a linked module gains its names and DWARF before it is packaged, and the strip keeps
    // them; a core module packaged as it is gets nothing written into it, and a product package strips everything.
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    public void PackagerWritesDebugInformationIntoTheLinkedModuleAndKeepsItThroughTheStrip(bool linked, bool plain,
        bool withDebugInformation)
    {
        using var files = new ComponentModelTestFiles();
        var core = files.Create("core.wasm", 0);
        var runtime = linked ? files.Create("runtime.wasm", 0) : null;
        var wit = files.Create("contract.wit", 0);
        var output = files.PathFor("component.wasm");
        var tools = new RecordingWasmTools();
        var linker = new RecordingCoreModuleLinker();
        var debugLines = new RecordingDebugInformation();
        var debug = withDebugInformation ? new WasmDebugInformation("program.wasm.method-symbols", "/src") : null;
        InvokePackage(
            AsPackager(new ComponentPackager(
                new ComponentPackageInputValidator(new SystemFileExistence(), new SystemDirectoryExistence()),
                new ComponentPackageWorkspaceFactory(new SystemDirectoryCreator(), new SystemDirectoryDeleter()),
                new ComponentPackageExecution(new ComponentPackageOperationRunner(tools), linker, new SystemFileMover(),
                    new RecordingImportValidator(), debugLines),
                new RecordingCapability())),
            new ComponentPackageRequest(core, wit, null, output, ComponentTarget.Wasm32Wasi03, runtime)
            {
                DebugInformation = debug,
                PlainCoreModule = plain,
            });

        if (linked) Assert.Same(debug, linker.Request!.DebugInformation);
        if (linked && debug is not null) Assert.Equal([(linker.Request!.OutputPath, debug)], debugLines.Calls);
        else Assert.Empty(debugLines.Calls);
        var strip = Assert.Single(tools.Invocations, invocation => invocation[0] == "strip");
        Assert.Equal(debug is null ? ["strip", "--all"] : ["strip", "--delete", ComponentPackageExecution.NonDebugSections],
            strip[..^3]);
    }

    private static void InvokeLink(
        IComponentCoreModuleLinker linker,
        string application,
        string runtime,
        string output,
        ComponentTarget target) => linker.Link(new(
            application,
            runtime,
            output,
            target));

    private static void InvokePackage(
        IComponentPackager packager,
        ComponentPackageRequest request) => packager.Package(request);

    private static IComponentCoreModuleLinker AsLinker(object linker) =>
        (IComponentCoreModuleLinker)linker;

    private static IComponentPackager AsPackager(object packager) =>
        (IComponentPackager)packager;

    private sealed class RecordingMergeRunner : IComponentCoreModuleMergeRunner
    {
        public ToolResult Result { get; init; } = new(0, string.Empty, string.Empty);
        public ComponentCoreModuleMergeRequest? Request { get; private set; }

        public void Run(ComponentCoreModuleMergeRequest request)
        {
            Request = request;
            if (Result.ExitCode != 0)
            {
                throw new CompilerException(new CompilerDiagnostic(
                    DiagnosticCode.ComponentToolchain,
                    Result.StandardError));
            }
        }
    }

    private sealed class RecordingImportValidator : IPlainCoreModuleImportValidator
    {
        public int Calls { get; private set; }

        public void Validate(string modulePath)
        {
            Assert.True(File.Exists(modulePath));
            Calls++;
        }
    }

    private sealed class RecordingWasmTools : IWasmTools
    {
        public List<string> Operations { get; } = [];
        public List<string[]> Invocations { get; } = [];

        public ToolResult Run(params IEnumerable<string> arguments)
        {
            var values = arguments.ToArray();
            Invocations.Add(values);
            Operations.Add(values[0] switch
            {
                "component" when values[1] == "embed" => "component embed",
                "component" when values[1] == "new" => "component new",
                "strip" => "strip",
                "validate" => "validate",
                _ => string.Join(' ', values),
            });
            if (values.Contains("--output"))
            {
                var output = values[Array.IndexOf(values, "--output") + 1];
                File.WriteAllBytes(output, [0]);
            }
            return new(0, string.Empty, string.Empty);
        }
    }

    private sealed class RecordingEnvironmentShim : IEmscriptenEnvironmentShimWriter
    {
        public int Writes { get; private set; }

        public void Write(string outputPath, ComponentTarget target) => Writes++;
    }

    private sealed class NoopSnapshots : IStartupSnapshotEvaluator
    {
        public void Evaluate(string modulePath, ComponentTarget target, bool keepNames, bool relaxedSimd)
        {
        }
    }

    private sealed class RecordingOptimizer : IComponentCoreModuleOptimizer
    {
        public int Calls { get; private set; }
        public string InputPath { get; private set; } = string.Empty;
        public string OutputPath { get; private set; } = string.Empty;

        public void Optimize(
            string inputPath,
            string outputPath,
            ComponentTarget target,
            FinalWasmOptimization optimization,
            bool converge,
            bool lowMemoryUnused,
            bool keepNames,
            bool mergeSimilarFunctions,
            LoopBranchLayoutPolicy loopBranchLayout,
            CommutativeOperandOrderPolicy commutativeOperandOrder,
            LoopValueHoldingPolicy loopValueHolding,
            bool relaxedSimd,
            bool functionEffects)
        {
            Calls++;
            InputPath = inputPath;
            OutputPath = outputPath;
        }
    }

    private sealed class RecordingCapability : IComponentPackagingCapability
    {
        public ComponentTarget? Target { get; private set; }

        public void EnsureSupported(ComponentTarget target) => Target = target;
    }

    private sealed class RecordingCoreModuleLinker : IComponentCoreModuleLinker
    {
        public int Calls { get; private set; }
        public ComponentCoreModuleLinkRequest? Request { get; private set; }

        public void Link(ComponentCoreModuleLinkRequest request)
        {
            Calls++;
            Request = request;
        }
    }

    private sealed class RecordingHostShim : INetWasmHostComponentShimWriter
    {
        public int Writes { get; private set; }

        public void Write(NetWasmHostComponentShimRequest request) => Writes++;
    }

    private sealed class RecordingManagedExecutableAdapter :
        IManagedExecutableComponentAdapterWriter
    {
        public int Writes { get; private set; }
        public ManagedExecutableComponentAdapterRequest? Request { get; private set; }

        public void Write(ManagedExecutableComponentAdapterRequest request)
        {
            Writes++;
            Request = request;
        }
    }
}
