// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Hosting.Build.JavaScript;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Hosting.Build.Tests;

public sealed class CommandHostTests
{
    private static readonly PageHostFile Program = new("App.wasm", "program", "00", 1);

    [Fact]
    public void TheEntryRunsTheProgramWithTheBuildsValues()
    {
        var source = new CommandHostSourceWriter().Write(new("/hosting", "/entry.mjs", [new("b", "/b.mjs"), new("a", "/a.mjs")],
            ["App", "one"], [new("MODE", "test")], ["wall"], "denyAll", true, [], true)
        { ProgramPath = "/program.mjs" });
        Assert.Contains("import { createHostCommand } from ", source, StringComparison.Ordinal);
        Assert.Contains("/host-command-browser.mjs\";", source, StringComparison.Ordinal);
        Assert.Contains("export const run = createHostCommand({", source, StringComparison.Ordinal);
        Assert.Contains("  files: netWasmHostFiles(),", source, StringComparison.Ordinal);
        Assert.Contains("\"one\"", source, StringComparison.Ordinal);
        Assert.Contains("MODE", source, StringComparison.Ordinal);
        Assert.True(source.IndexOf("/a.mjs", StringComparison.Ordinal) < source.IndexOf("/b.mjs", StringComparison.Ordinal));
        Assert.DoesNotContain("fileMounts", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFilesFollowTheBundleInAFunction()
    {
        var module = new CommandHostModuleWriter(new Parts()).Write("bundled();", [Program]);
        Assert.Equal("bundled();\nfunction netWasmHostFiles() {\nconst files = App.wasm;\nreturn files;\n}\n", module.ReplaceLineEndings("\n"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyAProgramThatUsesFilesDeclaresItsMounts(bool fileMounts)
    {
        var types = new CommandRunDeclarationWriter().Write(fileMounts);
        Assert.Contains("export declare function run(options?: NetWasmRunOptions): Promise<NetWasmExecutionResult>;", types, StringComparison.Ordinal);
        string[] mounts = ["export type NetWasmMountSource", "function mount(", "function unmount(", "function sync("];
        Assert.All(mounts, text => Assert.Equal(fileMounts, types.Contains(text, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheModuleAndItsTypesAreWrittenFromOneRequest(bool fileMounts)
    {
        using var directory = TemporaryDirectory.Create();
        var bundle = Path.Combine(directory.Path, "bundle.mjs");
        var module = Path.Combine(directory.Path, "site", "App.mjs");
        var types = Path.Combine(directory.Path, "types", "App.d.mts");
        File.WriteAllText(bundle, "bundle");
        var parts = new Parts();
        new CommandHostFileWriter(parts, parts).Write(new(bundle, module, types, [Program], fileMounts));
        Assert.Equal("bundle;App.wasm\n", File.ReadAllText(module));
        Assert.Equal(fileMounts ? "mounts\n" : "no mounts\n", File.ReadAllText(types));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTaskPassesThePublishedFiles(bool fileMounts)
    {
        var parts = new Parts();
        var (task, engine) = Task(new NetWasmWriteCommandHostTask(parts, new PageHostFileSelector()));
        task.FileMounts = fileMounts;
        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        var request = parts.Request!;
        Assert.Equal((Path.GetFullPath("bundle.mjs"), Path.GetFullPath("App.mjs"), Path.GetFullPath("App.d.mts"), fileMounts),
            (request.BundlePath, request.OutputPath, request.DeclarationPath, request.FileMounts));
        Assert.Equal(new PageHostFileSelector().Select(task.PublishedFiles), request.Files);
        Assert.NotEmpty(request.Files);
    }

    [Fact]
    public void TheTasksOwnWriterReportsAFailure()
    {
        var (task, engine) = Task(new NetWasmWriteCommandHostTask());
        task.BundlePath = "missing-bundle.mjs";
        Assert.False(task.Execute());
        var error = Assert.Single(engine.Errors);
        Assert.StartsWith("NWSDK132: ", error, StringComparison.Ordinal);
        Assert.Contains("missing-bundle.mjs", error, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingValuesAreRejected()
    {
        var parts = new Parts();
        var module = new CommandHostModuleWriter(parts);
        Assert.Throws<ArgumentNullException>("request", () => new CommandHostSourceWriter().Write(null!));
        Assert.Throws<ArgumentNullException>("files", () => new CommandHostModuleWriter(null!));
        Assert.Throws<ArgumentNullException>("bundle", () => module.Write(null!, []));
        Assert.Throws<ArgumentNullException>("files", () => module.Write("", null!));
        Assert.Throws<ArgumentNullException>("modules", () => new CommandHostFileWriter(null!, parts));
        Assert.Throws<ArgumentNullException>("declarations", () => new CommandHostFileWriter(parts, null!));
        Assert.Throws<ArgumentNullException>("request", () => new CommandHostFileWriter(parts, parts).Write(null!));
        Assert.Throws<ArgumentNullException>("declarations", () => new CommandRunModuleWriter(null!));
        Assert.Throws<ArgumentNullException>("writer", () => new NetWasmWriteCommandHostTask(null!, new PageHostFileSelector()));
        Assert.Throws<ArgumentNullException>("files", () => new NetWasmWriteCommandHostTask(parts, null!));
    }

    private static (NetWasmWriteCommandHostTask Task, RecordingEngine Engine) Task(NetWasmWriteCommandHostTask task)
    {
        var engine = new RecordingEngine();
        task.BuildEngine = engine;
        task.BundlePath = "bundle.mjs";
        task.OutputPath = "App.mjs";
        task.DeclarationPath = "App.d.mts";
        var program = new TaskItem("item");
        program.SetMetadata("RelativePath", "App.wasm");
        program.SetMetadata("Role", "application");
        program.SetMetadata("Sha256", "00");
        program.SetMetadata("Size", "1");
        task.PublishedFiles = [program];
        return (task, engine);
    }

    // Every collaborator of the command host's writers.
    private sealed class Parts : IHostFileListWriter, ICommandHostModuleWriter, ICommandRunDeclarationWriter, ICommandHostFileWriter
    {
        public CommandHostRequest? Request { get; private set; }

        string IHostFileListWriter.Write(string name, IEnumerable<PageHostFile> files) => $"const {name} = {Names(files)};\n";

        string ICommandHostModuleWriter.Write(string bundle, IReadOnlyList<PageHostFile> files) => $"{bundle};{Names(files)}\r\n";

        string ICommandRunDeclarationWriter.Write(bool fileMounts) => fileMounts ? "mounts\r\n" : "no mounts\r\n";

        void ICommandHostFileWriter.Write(CommandHostRequest request) => Request = request;

        private static string Names(IEnumerable<PageHostFile> files) => string.Join(',', files.Select(file => file.Name));
    }

    private sealed class RecordingEngine : IBuildEngine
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
            string projectFileName, string[] targetNames, System.Collections.IDictionary globalProperties,
            System.Collections.IDictionary targetOutputs) => true;
    }
}
