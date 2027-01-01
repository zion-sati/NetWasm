// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Hosting.Build.JavaScript;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Hosting.Build.Tests;

public sealed class NetWasmWriteWorkerEntriesTaskTests
{
    [Fact]
    public void HostTaskBindsEveryRequiredModuleToOneSource()
    {
        var writer = new RecordingWriter();
        var task = new NetWasmWriteWorkerHostEntryTask(writer)
        {
            HostingJavaScriptRoot = Path.GetFullPath("hosting"),
            OutputPath = Path.GetFullPath("worker-entry.mjs"),
            Imports =
            [
                Item("increment", ("Module", "consumer.worker"), ("Name", "increment"), ("Function", "increment")),
                Item("read", ("Module", "consumer.worker"), ("Name", "read"), ("Function", "read")),
            ],
            Modules = [Item("consumer.mjs", ("Module", "consumer.worker"))],
            Arguments = [new TaskItem("argument")],
            EnvironmentVariables = [Item("MODE", ("Value", "test"))],
            ProgramPath = "program.mjs",
        };

        Assert.True(task.Execute());

        var request = Assert.IsType<WorkerHostEntryRequest>(writer.Host);
        Assert.Equal(new BrowserJavaScriptModule("consumer.worker", Path.GetFullPath("consumer.mjs")), Assert.Single(request.Modules));
        Assert.Equal(["argument"], request.Arguments.ToArray());
        Assert.Equal(new WorkerEnvironmentVariable("MODE", "test"), Assert.Single(request.Environment));
        Assert.False(request.HotReload);

        task.HotReload = true;
        Assert.True(task.Execute());
        Assert.True(writer.Host!.HotReload);
    }

    // The final module calls an import module's functions, and JSHost.ImportAsync names a module that no import does.
    [Fact]
    public void HostTaskBindsWholeImportModules()
    {
        var writer = new RecordingWriter();
        var task = new NetWasmWriteWorkerHostEntryTask(writer)
        {
            HostingJavaScriptRoot = Path.GetFullPath("hosting"),
            OutputPath = Path.GetFullPath("worker-entry.mjs"),
            Imports = [Item("increment", ("Module", "consumer.worker"), ("Name", "increment"), ("Function", "increment"))],
            ImportModules = [new TaskItem("consumer.worker"), new TaskItem("host_ui")],
            ModuleImports = [new TaskItem("late")],
            Modules = [Item("consumer.mjs", ("Module", "consumer.worker")), Item("host-ui.mjs", ("Module", "host_ui")),
                Item("late.mjs", ("Module", "late"))],
            ProgramPath = "program.mjs",
        };

        Assert.True(task.Execute());

        Assert.Equal(["consumer.worker", "host_ui", "late"],
            Assert.IsType<WorkerHostEntryRequest>(writer.Host).Modules.Select(module => module.Module));
    }

    [Fact]
    public void HostTaskRejectsMissingModuleSources()
    {
        var build = new RecordingBuildEngine();
        var task = new NetWasmWriteWorkerHostEntryTask(new RecordingWriter())
        {
            BuildEngine = build,
            HostingJavaScriptRoot = Path.GetFullPath("hosting"),
            OutputPath = Path.GetFullPath("worker-entry.mjs"),
            Imports = [Item("increment", ("Module", "consumer.worker"), ("Name", "increment"), ("Function", "increment"))],
            ProgramPath = "program.mjs",
        };
        Assert.False(task.Execute());
        Assert.Contains("NWSDK061", Assert.Single(build.Errors), StringComparison.Ordinal);
    }

    // Issue #128: a module for a feature trimming removed is left out rather than
    // failing the build, so a project pays only for the modules it uses.
    [Fact]
    public void HostTaskLeavesOutUnusedModules()
    {
        var writer = new RecordingWriter();
        var task = new NetWasmWriteWorkerHostEntryTask(writer)
        {
            HostingJavaScriptRoot = Path.GetFullPath("hosting"),
            OutputPath = Path.GetFullPath("worker-entry.mjs"),
            Imports = [Item("create", ("Module", "used.worker"), ("Name", "create"), ("Function", "create"))],
            Modules =
            [
                Item("used.mjs", ("Module", "used.worker"), ("NetWasmGeneratedWorkerClient", "true")),
                Item("unused.mjs", ("Module", "unused.worker"), ("NetWasmGeneratedWorkerClient", "true")),
                Item("extra.mjs", ("Module", "app.extra")),
            ],
            ProgramPath = "program.mjs",
        };
        Assert.True(task.Execute());
        Assert.Equal(new BrowserJavaScriptModule("used.worker", Path.GetFullPath("used.mjs")),
            Assert.Single(Assert.IsType<WorkerHostEntryRequest>(writer.Host).Modules));
    }

    [Fact]
    public void ClientTaskProjectsInteropMetadata()
    {
        var writer = new RecordingWriter();
        var task = new NetWasmWriteWorkerClientEntryTask(writer, new PageHostFileSelector())
        {
            HostingJavaScriptRoot = Path.GetFullPath("hosting"),
            WorkerFileName = "app.worker.mjs",
            OutputPath = Path.GetFullPath("client.mjs"),
            DeclarationPath = Path.GetFullPath("client.d.mts"),
            Exports =
            [
                Item("add", ("Name", "add"), ("Parameters", "[\"i32\",\"i32\"]"),
                    ("Result", "i32"), ("AsyncReturn", "task")),
            ],
        };

        Assert.True(task.Execute());

        var request = Assert.IsType<WorkerClientEntryRequest>(writer.Client);
        var export = Assert.Single(request.Exports);
        Assert.Equal("add", export.Name);
        Assert.Equal(["i32", "i32"], export.Parameters.ToArray());
        Assert.Equal("i32", export.Result);
        Assert.Equal("task", export.AsyncReturn);
        Assert.False(request.FileMounts);

        Assert.False(Assert.IsType<WorkerClientEntryRequest>(writer.Client).OpensLatestBuild);

        task.OpensLatestBuild = true;
        Assert.True(task.Execute());
        Assert.True(Assert.IsType<WorkerClientEntryRequest>(writer.Client).OpensLatestBuild);
    }

    [Fact]
    public void WitHostTaskProjectsBrowserCapabilities()
    {
        var writer = new RecordingWitWriter();
        var task = new NetWasmWriteWitWorkerHostEntryTask(writer)
        {
            HostingJavaScriptRoot = Path.GetFullPath("hosting"),
            OutputPath = Path.GetFullPath("worker-entry.mjs"),
            Arguments = [new TaskItem("argument")],
            ApplicationImports = [Item("events.mjs", ("Module", "example:app/events"),
                ("ArtifactPath", "imports/events.mjs"), ("FileHash", new string('A', 64)))],
            EnvironmentVariables = [Item("MODE", ("Value", "test"))],
            Clocks = [new TaskItem("wall")],
            Network = "denyAll",
            Randomness = false,
        };

        Assert.True(task.Execute());

        var request = Assert.IsType<WitWorkerHostEntryRequest>(writer.Request);
        Assert.Equal(["argument"], request.Arguments.ToArray());
        Assert.Equal(new WorkerEnvironmentVariable("MODE", "test"), Assert.Single(request.Environment));
        Assert.Equal(["wall"], request.Clocks.ToArray());
        Assert.Equal("denyAll", request.Network);
        Assert.False(request.Randomness);
        var binding = Assert.Single(request.ApplicationImports);
        Assert.Equal("example:app/events", binding.Module);
        Assert.Equal("imports/events.mjs", binding.ArtifactPath);
        Assert.Equal(new string('a', 64), binding.Sha256);
    }

    [Fact]
    public void AnImportsOwnDigestGoesBeforeItsFiles()
    {
        var writer = new RecordingWitWriter();
        var task = new NetWasmWriteWitWorkerHostEntryTask(writer)
        {
            BuildEngine = new RecordingBuildEngine(),
            HostingJavaScriptRoot = "hosting",
            OutputPath = "worker.mjs",
            ApplicationImports = [Item("events.mjs", ("Module", "example:app/events"), ("ArtifactPath", "events.mjs"),
                ("Sha256", new string('B', 64)), ("FileHash", new string('A', 64)))],
            Network = "allowAll",
        };

        Assert.True(task.Execute());

        var request = Assert.IsType<WitWorkerHostEntryRequest>(writer.Request);
        Assert.Equal(new string('b', 64), Assert.Single(request.ApplicationImports).Sha256);
    }

    [Fact]
    public void AnItemWithoutItsMetadataIsReported()
    {
        var build = new RecordingBuildEngine();
        var task = new NetWasmWriteWorkerHostEntryTask(new RecordingWriter())
        {
            BuildEngine = build,
            HostingJavaScriptRoot = "hosting",
            OutputPath = "worker.mjs",
            Imports = [Item("f")],
            ProgramPath = "program.mjs",
        };

        Assert.False(task.Execute());

        Assert.Contains(build.Errors, error => error.Contains("Worker item metadata", StringComparison.Ordinal));
    }

    [Fact]
    public void WitHostTaskReportsWriterFailure()
    {
        var build = new RecordingBuildEngine();
        var task = new NetWasmWriteWitWorkerHostEntryTask(new FailingWitWriter())
        {
            BuildEngine = build,
            HostingJavaScriptRoot = Path.GetFullPath("hosting"),
            OutputPath = Path.GetFullPath("worker-entry.mjs"),
            Network = "denyAll",
        };

        Assert.False(task.Execute());
        Assert.Contains("NWSDK066", Assert.Single(build.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void ClientTaskReportsMalformedMetadata()
    {
        var build = new RecordingBuildEngine();
        var task = new NetWasmWriteWorkerClientEntryTask(new RecordingWriter(), new PageHostFileSelector())
        {
            BuildEngine = build,
            HostingJavaScriptRoot = Path.GetFullPath("hosting"),
            WorkerFileName = "app.worker.mjs",
            OutputPath = Path.GetFullPath("client.mjs"),
            DeclarationPath = Path.GetFullPath("client.d.mts"),
            Exports = [Item("add", ("Name", "add"), ("Parameters", "invalid"), ("Result", "i32"))],
        };

        Assert.False(task.Execute());
        Assert.Contains("NWSDK062", Assert.Single(build.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void ClientTaskTypesExportsWithTheirNamesAndNullability()
    {
        using var directory = TemporaryDirectory.Create();
        var declarations = Path.Combine(directory.Path, "client.d.mts");
        var task = new NetWasmWriteWorkerClientEntryTask
        {
            BuildEngine = new RecordingBuildEngine(),
            HostingJavaScriptRoot = Path.GetFullPath("hosting"),
            WorkerFileName = "app.worker.mjs",
            OutputPath = Path.Combine(directory.Path, "client.mjs"),
            DeclarationPath = declarations,
            PublishedFiles = [Item("App.wasm", ("RelativePath", "App.wasm"), ("Role", "application"), ("Sha256", "aa"), ("Size", "1"))],
            Exports =
            [
                Item("greet", ("Name", "greet"), ("Parameters", "[\"string\",\"string\"]"), ("Result", "string"),
                    ("ParameterNames", "[\"name\",\"title\"]"), ("NonNullableParameters", "[true,false]"),
                    ("NonNullableResult", "true")),
            ],
        };

        Assert.True(task.Execute());
        Assert.Contains(
            "\"greet\"(name: string, title: string | null, options?: NetWasmWorkerCallOptions): Promise<string>;",
            File.ReadAllText(declarations), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[\"object\"]", "void")]
    [InlineData("[]", "object[]")]
    public void ClientTaskRejectsJSObjectExportsWithADedicatedDiagnostic(string parameters, string result)
    {
        var build = new RecordingBuildEngine();
        var task = new NetWasmWriteWorkerClientEntryTask
        {
            BuildEngine = build,
            HostingJavaScriptRoot = Path.GetFullPath("hosting"),
            WorkerFileName = "app.worker.mjs",
            OutputPath = Path.GetFullPath("client.mjs"),
            DeclarationPath = Path.GetFullPath("client.d.mts"),
            PublishedFiles = [Item("App.wasm", ("RelativePath", "App.wasm"), ("Role", "application"), ("Sha256", "aa"), ("Size", "1"))],
            Exports = [Item("focus", ("Name", "focus"), ("Parameters", parameters), ("Result", result))],
        };

        Assert.False(task.Execute());
        var error = Assert.Single(build.Errors);
        Assert.StartsWith("NWSDK081: JavaScript export 'focus' passes a JSObject", error, StringComparison.Ordinal);
        Assert.Contains("NetWasmJavaScriptHosts=page", error, StringComparison.Ordinal);
    }

    [Fact]
    public void AGeneratedHostGetsItsProgramFilesAndMounts()
    {
        var writer = new RecordingWriter();
        Assert.True(new NetWasmWriteWorkerHostEntryTask(writer)
        {
            HostingJavaScriptRoot = Path.GetFullPath("hosting"),
            OutputPath = Path.GetFullPath("worker-entry.mjs"),
            ProgramPath = "program.mjs",
            FileMounts = true,
            StackTraceNames = true,
            TypeNames = "symbols",
        }.Execute());
        Assert.Equal(TypeNameReader.Symbols, writer.Host!.TypeNames);
        Assert.Equal((Path.GetFullPath("program.mjs"), true, true),
            (writer.Host.ProgramPath, writer.Host.FileMounts, writer.Host.StackTraceNames));

        Assert.True(new NetWasmWriteWorkerClientEntryTask(writer, new PageHostFileSelector())
        {
            HostingJavaScriptRoot = Path.GetFullPath("hosting"),
            WorkerFileName = "app.worker.mjs",
            OutputPath = Path.GetFullPath("client.mjs"),
            DeclarationPath = Path.GetFullPath("client.d.mts"),
            Exports = [Item("add", ("Name", "add"), ("Parameters", "[]"), ("Result", "i32"))],
            PublishedFiles = [Item("App.wasm", ("RelativePath", "App.wasm"), ("Role", "application"), ("Sha256", "aa"), ("Size", "1"))],
        }.Execute());
        Assert.Equal(new PageHostFile("App.wasm", "program", "aa", 1), Assert.Single(writer.Client!.HostFiles));
        Assert.False(writer.Client.FileMounts);
    }

    [Fact]
    public void ConstructorsRejectMissingWriterAndComposeDefaults()
    {
        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteWorkerHostEntryTask(null!));
        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteWitWorkerHostEntryTask(null!));
        Assert.Throws<ArgumentNullException>("writer", () => new NetWasmWriteWorkerClientEntryTask(null!, new PageHostFileSelector()));
        Assert.Throws<ArgumentNullException>("files", () => new NetWasmWriteWorkerClientEntryTask(new RecordingWriter(), null!));
        Assert.NotNull(new NetWasmWriteWorkerHostEntryTask());
        Assert.NotNull(new NetWasmWriteWitWorkerHostEntryTask());
        Assert.NotNull(new NetWasmWriteWorkerClientEntryTask());
    }

    private static TaskItem Item(string include, params (string Name, string Value)[] metadata)
    {
        var item = new TaskItem(include);
        foreach (var (name, value) in metadata) item.SetMetadata(name, value);
        return item;
    }

    private sealed class RecordingWriter : IWorkerEntryWriter
    {
        public WorkerHostEntryRequest? Host { get; private set; }
        public WorkerClientEntryRequest? Client { get; private set; }
        public void WriteHost(WorkerHostEntryRequest request) => Host = request;
        public void WriteClient(WorkerClientEntryRequest request) => Client = request;
    }

    private sealed class RecordingWitWriter : IWitWorkerHostEntryWriter
    {
        public WitWorkerHostEntryRequest? Request { get; private set; }
        public void Write(WitWorkerHostEntryRequest request) => Request = request;
    }

    private sealed class FailingWitWriter : IWitWorkerHostEntryWriter
    {
        public void Write(WitWorkerHostEntryRequest request) =>
            throw new InvalidOperationException("failed");
    }

    private sealed class RecordingBuildEngine : IBuildEngine
    {
        public List<string> Errors { get; } = [];
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public int ColumnNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => string.Empty;
        public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e.Message ?? string.Empty);
        public void LogWarningEvent(BuildWarningEventArgs e) { }
        public void LogMessageEvent(BuildMessageEventArgs e) { }
        public void LogCustomEvent(CustomBuildEventArgs e) { }
        public bool BuildProjectFile(
            string projectFileName,
            string[] targetNames,
            System.Collections.IDictionary globalProperties,
            System.Collections.IDictionary targetOutputs) => true;
    }
}
