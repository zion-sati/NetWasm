// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.Tasks.JavaScriptHosts;
using NetWasm.Compiler.Tasks.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

public sealed class NetWasmWriteHostProgramTaskTests
{
    [Fact]
    public void AWrittenProgramIsTheOutput()
    {
        var writer = new RecordingWriter(null) { MountsFiles = true };
        var (task, engine) = Create(writer);
        task.Clocks = [new TaskItem("monotonic")];
        task.Randomness = true;
        Assert.True(task.Execute());
        var output = Path.GetFullPath("program.mjs");
        Assert.Equal(output, task.ProgramPath);
        Assert.True(task.MountsFiles);
        Assert.Equal(new HostProgramRequest("interop.json", "wasm64", "App.wasm",
            new Uri(Path.GetFullPath("hosting")).AbsoluteUri, output, new(false, true, true, false)), writer.Request! with { ServedInterfaces = [] });
        Assert.Empty(writer.Request.ServedInterfaces);
        Assert.Contains(engine.Messages, message => message.Contains("generated for this program", StringComparison.Ordinal));
    }

    [Fact]
    public void TheAppsOwnWasiModulesAreNamedByTheirFiles()
    {
        var writer = new RecordingWriter(null);
        var (task, _) = Create(writer);
        var bundled = new TaskItem("wasi:clocks/system-clock");
        bundled.SetMetadata("Path", "clock.mjs");
        task.ServedInterfaces = [bundled, new TaskItem("wasi:random/random")];
        Assert.True(task.Execute());
        Assert.Equal([
            new("wasi:clocks/system-clock", new Uri(Path.GetFullPath("clock.mjs")).AbsoluteUri),
            new("wasi:random/random", null),
        ], writer.Request!.ServedInterfaces);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheBuildSaysWhatKindOfHostItNeeds(bool command)
    {
        var writer = new RecordingWriter(null);
        var (task, _) = Create(writer);
        task.IsCommand = command;
        task.RelaxedSimd = command;
        task.UsesAdapter = !command;
        Assert.True(task.Execute());
        Assert.Equal((command, command, !command), (writer.Request!.IsCommand, writer.Request.RelaxedSimd, writer.Request.UsesAdapter));
    }

    [Theory]
    [InlineData("Bump", true)]
    [InlineData("", false)]
    [InlineData("Compact", false)]
    [InlineData("NetWasm", false)]
    [InlineData("NetWasmGen", false)]
    [InlineData("bump", false)]
    public void OnlyBumpNeverCollects(string collector, bool never)
    {
        var writer = new RecordingWriter(null);
        var (task, _) = Create(writer);
        task.GarbageCollector = collector;
        Assert.True(task.Execute());
        Assert.Equal(never, writer.Request!.NeverCollects);
    }

    [Fact]
    public void AGrantThatDoesNotExistIsABuildError()
    {
        var writer = new RecordingWriter(null);
        var (task, engine) = Create(writer);
        task.Network = "some";
        Assert.False(task.Execute());
        Assert.Null(writer.Request);
        Assert.Equal("NWSDK128: NetWasmNetworkPolicy 'some' must be allowAll or denyAll.", Assert.Single(engine.Errors));
    }

    [Fact]
    public void AProgramNoHostCanStartIsABuildError()
    {
        var writer = new RecordingWriter("it imports the module 'other'");
        var (task, engine) = Create(writer);
        task.Clocks = [new TaskItem("wall")];
        Assert.False(task.Execute());
        Assert.Empty(task.ProgramPath);
        Assert.False(task.MountsFiles);
        Assert.Equal(new(true, false, false, false), writer.Request!.Grants);
        Assert.Equal("NWSDK133: No JavaScript host can run this app: it imports the module 'other'.", Assert.Single(engine.Errors));
    }

    [Fact]
    public void AFailureIsABuildError()
    {
        var (task, engine) = Create(new FailingWriter());
        Assert.False(task.Execute());
        Assert.Empty(task.ProgramPath);
        Assert.Contains("NWSDK128", Assert.Single(engine.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void TheBuildsOwnWriterReadsRealFiles()
    {
        var engine = new RecordingEngine();
        var task = new NetWasmWriteHostProgramTask
        {
            BuildEngine = engine,
            InteropManifestPath = "missing.json",
            Target = "wasm32",
            ModulePath = "missing.wasm",
            HostingJavaScriptRoot = "hosting",
            OutputPath = "program.mjs",
            Network = "denyAll",
        };
        Assert.False(task.Execute());
        Assert.Contains("missing.wasm", Assert.Single(engine.Errors), StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>("programs", () => new NetWasmWriteHostProgramTask(null!, new HostGrantReader(), new RecordingNames()));
        Assert.Throws<ArgumentNullException>("grants", () => new NetWasmWriteHostProgramTask(new FailingWriter(), null!, new RecordingNames()));
        Assert.Throws<ArgumentNullException>("names", () => new NetWasmWriteHostProgramTask(new FailingWriter(), new HostGrantReader(), null!));
    }

    // A program that opens files may read the sidecar itself, and a host without a sidecar path reads it as it is.
    [Theory]
    [InlineData(false, "App.wasm.type-symbols", true)]
    [InlineData(true, "App.wasm.type-symbols", false)]
    [InlineData(false, "", false)]
    public void OnlyTheHostOfAProgramThatOpensNoFilesGetsItsNamesAsJson(bool opensFiles, string symbols, bool written)
    {
        var names = new RecordingNames();
        var (task, _) = Create(new RecordingWriter(null) { OpensFiles = opensFiles }, names);
        task.TypeSymbolsPath = symbols;
        task.TypeNamesOutputPath = "names.json";
        Assert.True(task.Execute());
        var output = Path.GetFullPath("names.json");
        Assert.Equal(written ? output : "", task.TypeNamesPath);
        Assert.Equal(written ? (symbols, output) : null, names.Written);
    }

    private sealed class RecordingNames : ITypeNameFileWriter
    {
        public (string Symbols, string Output)? Written { get; private set; }

        public void Write(string typeSymbolsPath, string outputPath) => Written = (typeSymbolsPath, outputPath);
    }

    private static (NetWasmWriteHostProgramTask Task, RecordingEngine Engine) Create(
        IHostProgramFileWriter writer, ITypeNameFileWriter? names = null)
    {
        var engine = new RecordingEngine();
        return (new(writer, new HostGrantReader(), names ?? new RecordingNames())
        {
            BuildEngine = engine,
            InteropManifestPath = "interop.json",
            Target = "wasm64",
            ModulePath = "App.wasm",
            HostingJavaScriptRoot = "hosting",
            OutputPath = "program.mjs",
            Network = "denyAll",
        }, engine);
    }

    private sealed class RecordingWriter(string? unsupported) : IHostProgramFileWriter
    {
        public HostProgramRequest? Request { get; private set; }

        public bool MountsFiles { get; init; }

        public bool OpensFiles { get; init; }

        public HostProgramResult Write(HostProgramRequest request)
        {
            Request = request;
            return new(unsupported, MountsFiles) { OpensFiles = OpensFiles };
        }
    }

    private sealed class RecordingEngine : IBuildEngine
    {
        public List<string> Errors { get; } = [];
        public List<string> Messages { get; } = [];
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public int ColumnNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => string.Empty;

        public bool BuildProjectFile(string projectFileName, string[] targetNames,
            System.Collections.IDictionary globalProperties, System.Collections.IDictionary targetOutputs) => false;

        public void LogCustomEvent(CustomBuildEventArgs e) { }
        public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e.Message ?? string.Empty);
        public void LogMessageEvent(BuildMessageEventArgs e) => Messages.Add(e.Message ?? string.Empty);
        public void LogWarningEvent(BuildWarningEventArgs e) { }
    }

    private sealed class FailingWriter : IHostProgramFileWriter
    {
        public HostProgramResult Write(HostProgramRequest request) => throw new InvalidOperationException("broken");
    }
}
