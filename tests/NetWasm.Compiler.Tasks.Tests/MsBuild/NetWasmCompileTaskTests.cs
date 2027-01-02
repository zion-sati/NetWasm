// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.Cli;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Tasks.MsBuild;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

public sealed class NetWasmCompileTaskTests
{
    // nwc.dll, which this test project references, beside the test assembly.
    private static readonly string Nwc = Path.Combine(AppContext.BaseDirectory, "nwc.dll");

    [Fact]
    public void WritesEveryOptionToTheResponseFile()
    {
        var task = CreateTask();
        task.NoLogo = true;
        task.CompileAsLibrary = true;
        task.Target = "wasm64";
        task.Optimization = "O3";
        task.References =
        [
            new TaskItem("CoreLib.dll"), new TaskItem("lib dir/Other.dll"), new TaskItem("lib/NetWasm,Version=v0.1/Lib.dll"),
            new TaskItem("contract-view.dll"),
        ];
        task.References[1].SetMetadata("NuGetPackageId", "Example.Library");
        task.References[1].SetMetadata("NuGetPackageVersion", "13.0.3");
        task.References[1].SetMetadata("PathInPackage", "lib/netstandard2.0/Other.dll");
        // A metadata facade listed among the references is compiled as metadata only.
        task.MetadataReferences = [new TaskItem("contract-view.dll")];
        task.MetadataReferences[0].SetMetadata("NuGetPackageId", "Framework.Backport");
        task.MetadataReferences[0].SetMetadata("NuGetPackageVersion", "4.5.5");
        task.MetadataReferences[0].SetMetadata("NetWasmOriginalReference", "original-contract.dll");
        task.Sources = [new TaskItem("Program.cs")];
        task.TypeSymbolsPath = "app.wasm.type-symbols";
        task.EmitStackTrace = true;
        task.TypeNames = "Full";
        task.GarbageCollector = "NetWasmGen";
        task.MethodSymbolsPath = "app.wasm.method-symbols";
        task.WitPath = "app.wit";
        task.WitWorld = "example:app/app";
        task.ImportModules = [new TaskItem("host_ui")];
        task.DiagnosticTracePath = "trace.json";
        task.DiagnosticLogPath = "compiler.jsonl";
        task.DiagnosticLogLevel = "Information";
        task.UseJavaScriptExportBoundary = true;
        task.HostFilesAnswerAtOnce = true;
        task.HostTakesOutput = true;
        task.HostGivesSymbols = true;
        task.StructuredDiagnostics = true;
        task.CompiledUnits = "false";
        task.VerifyCompiledUnits = true;
        task.LoadPatch = true;
        task.LoadedCompilerNotePath = "obj/loaded-compiler.json";
        task.LoadedCompilerServerPath = "site.json.server.json";
        task.CodeSplitting = true;
        task.RelaxedSimd = true;
        task.ProjectDirectory = "/project";
        task.PathMap = "/project=/_/";
        task.NativeWasmToolsPath = "native/wasm-tools";
        task.ManagedMethodInlining = "Disabled";
        task.ManagedLoopRotation = "Enabled";
        task.ManagedAllocationElimination = string.Empty;
        task.ManagedLoopVectorization = "Disabled";
        task.ManagedPureCallReuse = "Enabled";
        task.ManagedFieldLoadReuse = "Enabled";
        task.ManagedConditionalStoreMerging = "Enabled";
        task.ManagedInlineArrayData = "Enabled";
        task.ManagedQuotientReuse = "Enabled";
        task.ManagedIntegerCheckElimination = "Enabled";
        task.ManagedLoopInvariantExpressionHoisting = "Disabled";
        task.ManagedMulticastInlineDispatch = "Enabled";
        task.ManagedNewObjectNullCheckElimination = "Disabled";
        task.ManagedLoopStrengthReduction = "Disabled";
        task.ManagedRangeBranchFolding = "Enabled";
        task.ManagedUnwrittenStaticFieldFolding = "Disabled";
        task.ManagedConstantMathFolding = "Enabled";
        task.ManagedConditionalLoopVectorization = "Enabled";
        task.ManagedUntakenBranchElimination = "Disabled";
        task.StartupSnapshot = "Disabled";

        Assert.Equal(
            [
                "-nologo", "App.dll", "-target:library", "-platform:wasm64", "-optimize:O3", "-out:app.wasm",
                "-r:CoreLib.dll", "-r:\"lib dir/Other.dll\"", "-r:\"lib/NetWasm,Version=v0.1/Lib.dll\"",
                "-metadatareference:contract-view.dll", "-originalcontract:original-contract.dll",
                "-referenceorigin:\"lib dir/Other.dll\";package=Example.Library;version=13.0.3;asset=lib/netstandard2.0/Other.dll",
                "-referenceorigin:contract-view.dll;package=Framework.Backport;version=4.5.5;original=original-contract.dll",
                "-source:Program.cs", "-runtimelayout:layout.json",
                "-interopmanifest:interop.json", "-compilermetadata:metadata.json", "-callbackobject:app.callbacks.o",
                "-typesymbols:app.wasm.type-symbols", "-methodsymbols:app.wasm.method-symbols", "-typenames:Full",
                "-gc:NetWasmGen", "-wit:app.wit",
                "-world:example:app/app", "-importmodule:host_ui", "-diagnostictrace:trace.json",
                "-diagnosticlog:compiler.jsonl", "-diagnosticloglevel:Information", "-jsexportboundary+", "-hostfilesatonce+", "-hosttakesoutput+", "-hostgivessymbols+",
                "-structureddiagnostics+", "-compiledunits-", "-verifycompiledunits+",
                "-loadpatch+", "-loadedcompiler:obj/loaded-compiler.json", "-loadedcompilerserver:site.json.server.json", "-codesplitting+", "-relaxedsimd+", "-projectdirectory:/project", "-pathmap:/project=/_/", "-intermediatedirectory:obj/netwasm/",
                "-wasmtoolsnode:node", "-wasmtoolscommand:run.mjs", "-wasmtoolsmodule:wasm-tools.wasm",
                "-wasmtools:native/wasm-tools",
                "-managedmethodinlining:Disabled", "-managedlooprotation:Enabled", "-managedloopvectorization:Disabled",
                "-managedpurecallreuse:Enabled",
                "-managedfieldloadreuse:Enabled",
                "-managedconditionalstoremerging:Enabled",
                "-managedinlinearraydata:Enabled",
                "-managedquotientreuse:Enabled",
                "-managedintegercheckelimination:Enabled",
                "-managedloopinvariantexpressionhoisting:Disabled",
                "-managedmulticastinlinedispatch:Enabled",
                "-managednewobjectnullcheckelimination:Disabled",
                "-managedloopstrengthreduction:Disabled",
                "-managedrangebranchfolding:Enabled",
                "-managedunwrittenstaticfieldfolding:Disabled",
                "-managedconstantmathfolding:Enabled",
                "-managedconditionalloopvectorization:Enabled",
                "-manageduntakenbranchelimination:Disabled",
                "-startupsnapshot:Disabled",
            ],
            Lines(task.ResponseFileCommands));
    }

    // They are those of the build, but its load patch and its banner are not for the edits.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEditGetsTheBuildsArguments(bool noLogo)
    {
        var task = CreateTask();
        task.LoadPatch = true;
        task.CodeSplitting = true;
        task.NoLogo = noLogo;
        task.LoadedCompilerNotePath = "loaded-compiler.json";
        task.LoadedCompilerServerPath = "site.json.server.json";
        Assert.DoesNotContain(Lines(task.ResponseFileCommands), static line => line.StartsWith("-editfolder", StringComparison.Ordinal));
        task.EditArgumentsPath = Path.GetFullPath("/obj/fast-edit/nwc.rsp");

        var build = Lines(task.ResponseFileCommands);
        var edit = Lines(task.EditArguments());

        Assert.Contains("-editfolder:" + Path.GetFullPath("/obj/fast-edit"), build);
        Assert.Equal(["-nologo", .. build.Where(static line => line is not ("-loadpatch+" or "-nologo"))], edit);
        // A loaded nwc ends when it is asked for a compile that it was not started for, and the next one starts from nothing.
        Assert.Equal(Compile(build), Compile([.. edit, "-loadpatch+", "-edit:" + new string('a', 32)]));

        static IEnumerable<string> Compile(string[] lines) =>
            new CommandLineDescriber().Describe(new NwcArgumentReader(new NwcResponseFileReader(new SystemTextFileReader())).Read(lines, CompileCliOptions.Names));
    }

    // nwc reads every option the task writes, through the response file the task gives it: a switch the task writes
    // and nwc does not know fails every build that sets it (as -nativearchive once did, for every native archive).
    [Fact]
    public void NwcReadsEveryOptionTheTaskWrites()
    {
        var task = CreateTask();
        task.NoLogo = true;
        task.References = [new TaskItem("CoreLib.dll")];
        task.MetadataReferences = [new TaskItem("contract-view.dll")];
        task.MetadataReferences[0].SetMetadata("NetWasmOriginalReference", "original-contract.dll");
        task.Sources = [new TaskItem("Program.cs")];
        task.TypeSymbolsPath = "app.wasm.type-symbols";
        task.TypeNames = "Full";
        task.MethodSymbolsPath = "app.wasm.method-symbols";
        task.WitPath = "app.wit";
        task.WitWorld = "example:app/app";
        task.ImportModules = [new TaskItem("host_ui")];
        task.DiagnosticTracePath = "trace.json";
        task.DiagnosticLogPath = "compiler.jsonl";
        task.DiagnosticLogLevel = "Information";
        task.UseJavaScriptExportBoundary = true;
        task.StructuredDiagnostics = true;
        task.CompiledUnits = "true";
        task.VerifyCompiledUnits = true;
        task.CodeSplitting = true;
        task.RelaxedSimd = true;
        task.ProjectDirectory = "/project";
        task.PathMap = "/project=/_/";
        task.NativeWasmToolsPath = "native/wasm-tools";
        task.ManagedMethodInlining = "Disabled";
        task.LinkedNativeOnly = true;
        task.CallReplacementsPath = "obj/call-replacements.txt";
        task.MissingApiAsError = true;
        task.JavaScriptInteropAsError = true;
        var archive = new TaskItem("native/libExample.a");
        archive.SetMetadata("NetWasmLibraryName", "libExample");
        task.NativeLibraries = [archive];
        var feature = new TaskItem("System.Example.IsSupported");
        feature.SetMetadata("Value", "false");
        feature.SetMetadata("Trim", "true");
        task.RuntimeHostConfigurationOptions = [feature];
        var responseFile = Path.Combine(Path.GetTempPath(), $"nwc-{Guid.NewGuid():N}.rsp");
        File.WriteAllText(responseFile, task.ResponseFileCommands);

        NetWasm.Compiler.Cli.NwcArguments arguments;
        try
        {
            arguments = new NetWasm.Compiler.Cli.NwcArgumentReader(new NetWasm.Compiler.Cli.NwcResponseFileReader(
                new NetWasm.Compiler.Cli.SystemTextFileReader())).Read(
                    ["@" + responseFile],
                    NetWasm.Compiler.Cli.CompileCliOptions.Names);
        }
        finally
        {
            File.Delete(responseFile);
        }

        Assert.Contains("-nativearchive:libExample=native/libExample.a", Lines(task.ResponseFileCommands));
        Assert.Contains("-callreplacements:obj/call-replacements.txt", Lines(task.ResponseFileCommands));
        Assert.Contains("-missingapierror+", Lines(task.ResponseFileCommands));
        Assert.Contains("-javascriptinteroperror+", Lines(task.ResponseFileCommands));
        Assert.Empty(arguments.Errors);
    }

    [Fact]
    public void LeavesOptionalOptionsToNwcDefaults()
    {
        var task = CreateTask();
        task.MethodSymbolsPath = "app.wasm.method-symbols";

        Assert.Equal(
            [
                "App.dll", "-target:exe", "-platform:wasm32", "-optimize:Oz", "-out:app.wasm",
                "-runtimelayout:layout.json", "-interopmanifest:interop.json", "-compilermetadata:metadata.json",
                "-callbackobject:app.callbacks.o", "-intermediatedirectory:obj/netwasm/", "-wasmtoolsnode:node",
                "-wasmtoolscommand:run.mjs", "-wasmtoolsmodule:wasm-tools.wasm",
            ],
            Lines(task.ResponseFileCommands));
    }

    // Neither diagnostic report is asked for unless a build turns it on, nor is a program without exceptions.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PassesTheTimingsReceiverFlowReportAndBarebones(bool report)
    {
        var task = CreateTask();
        task.Timings = report;
        task.ReceiverFlowAudit = report;
        task.ValueSetAudit = report;
        task.Barebones = report;

        var lines = Lines(task.ResponseFileCommands);

        Assert.Equal(report, lines.Contains("-timings+"));
        Assert.Equal(report, lines.Contains("-receiverflowaudit+"));
        Assert.Equal(report, lines.Contains("-valuesetaudit+"));
        Assert.Equal(report, lines.Contains("-barebones+"));
    }

    // A build that found none has the command line it always had. One with a development server looks for it itself.
    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null, "-loadedcompilerended:obj/loaded-compiler.json")]
    [InlineData(false, "server.json", "-loadedcompiler:obj/loaded-compiler.json", "-loadedcompilerserver:server.json")]
    [InlineData(true, "server.json", "-loadedcompiler:obj/loaded-compiler.json", "-loadedcompilerserver:server.json")]
    public void TellsOfALoadedCompilerThatTheBuildEnded(bool ended, string? server, params string[] options)
    {
        var task = CreateTask();
        var plain = Lines(task.ResponseFileCommands);

        (task.LoadedCompilerNotePath, task.LoadedCompilerServerPath, task.LoadedCompilerEnded) = ("obj/loaded-compiler.json", server, ended);

        var lines = Lines(task.ResponseFileCommands);
        Assert.Equal(options, lines.Where(static line => line.StartsWith("-loadedcompiler", StringComparison.Ordinal)));
        Assert.Equal(plain, lines.Where(static line => !line.StartsWith("-loadedcompiler", StringComparison.Ordinal)));
    }

    [Fact]
    public void PassesEachAssemblyAPatchMayEdit()
    {
        var task = CreateTask();
        Assert.DoesNotContain(Lines(task.ResponseFileCommands), static line => line.StartsWith("-hotreloadassembly:", StringComparison.Ordinal));

        task.HotReloadAssemblies = [new TaskItem("App"), new TaskItem("Shared.Parts")];

        Assert.Equal(["-hotreloadassembly:App", "-hotreloadassembly:Shared.Parts"], Lines(task.ResponseFileCommands).Where(
            static line => line.StartsWith("-hotreloadassembly:", StringComparison.Ordinal)));
    }

    [Fact]
    public void PassesFoldedFeatureSwitchesAndTheTargetsLinkedLibraries()
    {
        var task = CreateTask();
        task.Target = "wasm32";
        task.RuntimeHostConfigurationOptions =
        [
            Option("System.Diagnostics.Tracing.EventSource.IsSupported", "false", trim: true),
            Option("Example.Data", "text", trim: true),
            Option("System.Globalization.Invariant", "true", trim: false),
            Option("System.Diagnostics.Metrics.Meter.IsSupported", "true", trim: true),
            Option("System.Diagnostics.Metrics.Meter.IsSupported", "False", trim: true),
            Option("Example.Feature.IsSupported", "true", trim: true),
        ];
        task.LinkedNativeOnly = true;
        task.NativeLibraries =
        [
            Library("libz", "wasm32"), Library("libz", "wasm32"), Library("libgpu", "wasm64"), Library("libplain", ""),
        ];

        var lines = Lines(task.ResponseFileCommands);

        Assert.Equal(
            [
                "-featureswitch:Example.Feature.IsSupported=true",
                "-featureswitch:System.Diagnostics.Metrics.Meter.IsSupported=false",
                "-featureswitch:System.Diagnostics.Tracing.EventSource.IsSupported=false",
            ],
            lines.Where(line => line.StartsWith("-featureswitch:", StringComparison.Ordinal)));
        Assert.Equal(
            [
                "-runtimeproperty:Example.Data=text",
                "-runtimeproperty:Example.Feature.IsSupported=true",
                "-runtimeproperty:System.Diagnostics.Metrics.Meter.IsSupported=False",
                "-runtimeproperty:System.Diagnostics.Tracing.EventSource.IsSupported=false",
                "-runtimeproperty:System.Globalization.Invariant=true",
            ],
            lines.Where(line => line.StartsWith("-runtimeproperty:", StringComparison.Ordinal)));
        Assert.Contains("-linkednativeonly+", lines);
        Assert.Equal(
            ["-nativelibrary:libplain", "-nativelibrary:libz"],
            lines.Where(line => line.StartsWith("-nativelibrary:", StringComparison.Ordinal)));

        static TaskItem Option(string name, string value, bool trim)
        {
            var item = new TaskItem(name);
            item.SetMetadata("Value", value);
            if (trim) item.SetMetadata("Trim", "true");
            return item;
        }

        static TaskItem Library(string name, string target)
        {
            var item = new TaskItem($"/native/{name}.a");
            item.SetMetadata("NetWasmLibraryName", name);
            item.SetMetadata("WasmTarget", target);
            return item;
        }
    }

    // NetWasmTypeNames reaches nwc by name; nwc derives what it writes and whether the program reads names.
    [Theory]
    [InlineData("Full")]
    [InlineData("ExceptionTypeNamesOnly")]
    [InlineData("None")]
    public void PassesTheTypeNameScopeByName(string scope)
    {
        var task = CreateTask();
        task.TypeNames = scope;

        Assert.Contains($"-typenames:{scope}", Lines(task.ResponseFileCommands));
    }

    [Fact]
    public void APlainCoreModuleCompilesWithTheCoreModuleTarget()
    {
        var task = CreateTask();
        task.CompileAsLibrary = true;
        task.PlainCoreModule = true;

        Assert.Equal("-target:coremodule", Lines(task.ResponseFileCommands)[1]);
    }

    [Fact]
    public void RunsNwcDirectlyOrItsAssemblyOnTheDotNetHost()
    {
        var native = CreateTask();
        native.CompilerPath = "/tools/bin/nwc";
        var managed = CreateTask();
        managed.CompilerPath = "/build/nwc.dll";

        Assert.Equal("/tools/bin/nwc", native.FullPathToTool);
        Assert.Empty(native.CommandLineCommands);
        Assert.Equal("dotnet", managed.FullPathToTool);
        Assert.Equal("/build/nwc.dll", managed.CommandLineCommands);
    }

    // The .NET runtime reads the limit, so nwc needs no option of its own.
    [Theory]
    [InlineData("", 8, null)]
    [InlineData("4", 8, "DOTNET_PROCESSOR_COUNT=4")]
    [InlineData("12", 16, "DOTNET_PROCESSOR_COUNT=12")]
    [InlineData("8", 8, null)]
    public void LimitsTheCoresNwcCounts(string value, int processors, string? expected)
    {
        var task = CreateTask();
        task.MaxCpuCount = value;

        task.LimitCores(processors);

        Assert.Equal(expected, task.EnvironmentVariables?.Single());
        Assert.DoesNotContain("cpu", task.ResponseFileCommands, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheCoreLimitKeepsOtherVariables()
    {
        var task = CreateTask();
        task.EnvironmentVariables = ["EXAMPLE=1"];
        task.MaxCpuCount = "2";

        task.LimitCores(8);

        Assert.Equal(["EXAMPLE=1", "DOTNET_PROCESSOR_COUNT=2"], task.EnvironmentVariables);
    }

    [Fact]
    public void AnInvalidCoreLimitFailsBeforeNwcStarts()
    {
        var build = new RecordingBuildEngine();
        var task = CreateTask();
        task.BuildEngine = build;
        task.MaxCpuCount = "many";

        Assert.False(task.Execute());

        Assert.Contains("NetWasmMaxCpuCount must be", Assert.Single(build.Errors).Message, StringComparison.Ordinal);
        Assert.Empty(build.Messages);
    }

    [Fact]
    public void CompilesThroughNwcAndLogsItsOutput()
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("Worker", """
            using System.Runtime.InteropServices.JavaScript;
            public static class Worker
            {
                [JSExport("add")]
                public static int Add(int left, int right) => left + right;
            }
            """);
        // A package's TFM folder, such as lib/NetWasm,Version=v0.1, holds a comma
        // that a reference list would otherwise split at.
        var coreLib = Path.Combine(assets.Directory, "packages dir", "NetWasm,Version=v0.1", "NetWasm.CoreLib.dll");
        Directory.CreateDirectory(Path.GetDirectoryName(coreLib)!);
        File.Copy(assets.CoreLib, coreLib);
        var build = new RecordingBuildEngine();
        var task = CreateTask(assets.Directory);
        task.BuildEngine = build;
        task.CompilerPath = Nwc;
        task.InputAssemblyPath = library;
        task.References = [new TaskItem(coreLib)];
        task.CompileAsLibrary = true;
        task.UseJavaScriptExportBoundary = true;
        task.Optimization = "None";
        task.EditArgumentsPath = Path.Combine(assets.Directory, "edits", "nwc.rsp");
        Directory.CreateDirectory(Path.GetDirectoryName(task.EditArgumentsPath)!);

        Assert.True(task.Execute(), string.Join('\n', build.Errors.Select(error => error.Message)));

        Assert.Empty(build.Errors);
        Assert.True(File.Exists(task.CoreModulePath));
        Assert.Equal(task.EditArguments(), File.ReadAllText(task.EditArgumentsPath));
        Assert.Equal("", task.EditArgumentsFailure);
        Assert.Contains(build.Messages, message =>
            message.Importance == MessageImportance.High &&
            message.Message == "NetWasm: Compiling Worker.dll for wasm32...");
        Assert.Contains(build.Messages, message =>
            message.Importance == MessageImportance.High &&
            message.Message is { } text && text.StartsWith("NetWasm Compiler version ", StringComparison.Ordinal));
        Assert.Contains(build.Messages, message =>
            message.Importance == MessageImportance.High &&
            message.Message is { } text && text.StartsWith("NetWasm: Managed compilation completed.", StringComparison.Ordinal));
        Assert.Equal(
            $"NetWasm: Wrote {Path.GetFullPath(task.CoreModulePath)}.",
            build.Messages[^1].Message);

        // Without that file the build is as good as any other.
        Directory.Delete(Path.GetDirectoryName(task.EditArgumentsPath)!, recursive: true);

        Assert.True(task.Execute(), string.Join('\n', build.Errors.Select(error => error.Message)));

        Assert.Contains(task.EditArgumentsPath, task.EditArgumentsFailure, StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsNwcErrorsAsBuildErrors()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"netwasm-compile-task-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var build = new RecordingBuildEngine();
            var task = CreateTask(directory);
            task.BuildEngine = build;
            task.CompilerPath = Nwc;
            task.NoLogo = true;
            task.InputAssemblyPath = Path.Combine(directory, "Missing.dll");

            Assert.False(task.Execute());

            var error = Assert.Single(build.Errors);
            Assert.Equal("NW1014", error.Code);
            Assert.Contains("Missing.dll", error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(build.Messages, message =>
                message.Message is { } text && text.StartsWith("NetWasm: Wrote", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static NetWasmCompileTask CreateTask(string? directory = null)
    {
        string PathTo(string name) => directory is null ? name : Path.Combine(directory, name);
        return new()
        {
            CompilerPath = "nwc",
            InputAssemblyPath = "App.dll",
            CoreModulePath = PathTo("app.wasm"),
            RuntimeLayoutPath = PathTo("layout.json"),
            InteropManifestPath = PathTo("interop.json"),
            CompilerMetadataPath = PathTo("metadata.json"),
            NativeCallbackObjectPath = PathTo("app.callbacks.o"),
            IntermediateDirectory = directory is null ? "obj/netwasm/" : Path.Combine(directory, "obj"),
            WasmToolsNodePath = "node",
            WasmToolsCommandPath = "run.mjs",
            WasmToolsModulePath = "wasm-tools.wasm",
        };
    }

    private static string[] Lines(string text) =>
        text.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    private sealed class RecordingBuildEngine : IBuildEngine
    {
        public List<BuildErrorEventArgs> Errors { get; } = [];
        public List<BuildMessageEventArgs> Messages { get; } = [];
        public int ColumnNumberOfTaskNode => 0;
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => string.Empty;

        public bool BuildProjectFile(
            string projectFileName,
            string[] targetNames,
            System.Collections.IDictionary globalProperties,
            System.Collections.IDictionary targetOutputs) => false;

        public void LogCustomEvent(CustomBuildEventArgs e)
        {
        }

        public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e);

        public void LogMessageEvent(BuildMessageEventArgs e) => Messages.Add(e);

        public void LogWarningEvent(BuildWarningEventArgs e)
        {
        }
    }
}
