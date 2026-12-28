// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using Microsoft.Build.Framework;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Tasks.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

public sealed class NetWasmEndLoadedCompilerTaskTests
{
    [Fact]
    public void ABuildGoesOnOnceItHasEnded()
    {
        var compilers = new Compilers();
        var engine = new RecordingBuildEngine();

        var task = new NetWasmEndLoadedCompilerTask(compilers) { BuildEngine = engine, NotePath = "obj/loaded-compiler.json" };

        Assert.True(task.Execute());

        Assert.True(task.Ended);

        Assert.Equal([Path.GetFullPath("obj/loaded-compiler.json")], compilers.Asked);
        Assert.Empty(engine.Errors);
    }

    // Two compilers would write the same files.
    [Fact]
    public void ABuildFailsBesideOneThatStays()
    {
        var engine = new RecordingBuildEngine();

        var task = new NetWasmEndLoadedCompilerTask(new Compilers { Reason = "obj/note can't be read" }) { BuildEngine = engine, NotePath = "note" };

        Assert.False(task.Execute());

        Assert.False(task.Ended);

        var error = Assert.Single(engine.Errors);
        Assert.Equal("NWSDK147: obj/note can't be read.", error.Message);
    }

    [Fact]
    public void ALongWaitForItsEndIsTold()
    {
        var engine = new RecordingBuildEngine();

        Assert.True(new NetWasmEndLoadedCompilerTask(new Compilers { TakesLong = true }) { BuildEngine = engine, NotePath = "note" }.Execute());

        var message = Assert.Single(engine.Messages);
        Assert.Equal((MessageImportance.High, "NetWasm: Waiting for process 7, which compiles this project for dotnet watch, to end..."), (message.Importance, message.Message));
        Assert.Empty(engine.Errors);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFileThatCannotBeDeletedIsAnError(bool denied)
    {
        var engine = new RecordingBuildEngine();
        var compilers = new Compilers { Failure = denied ? new UnauthorizedAccessException("denied") : new IOException("denied") };

        Assert.False(new NetWasmEndLoadedCompilerTask(compilers) { BuildEngine = engine, NotePath = "note" }.Execute());

        Assert.Equal("NWSDK147: Could not end the compiler that dotnet watch uses for this project: denied", Assert.Single(engine.Errors).Message);
    }

    // With the services a build has: the file of one that is gone is deleted.
    [Fact]
    public void TheFileOfOneThatIsGoneIsDeleted()
    {
        var note = Path.GetTempFileName();
        File.WriteAllText(note, """{"Name":"0123456789abcdef0123456789abcdef","Process":{"Id":2147483647,"Started":"2026-12-27T00:00:00Z","Program":"/tools/nwc"}}""");

        Assert.True(new NetWasmEndLoadedCompilerTask { BuildEngine = new RecordingBuildEngine(), NotePath = note }.Execute());

        Assert.False(File.Exists(note));
        Assert.Throws<ArgumentNullException>("compilers", () => new NetWasmEndLoadedCompilerTask(null!));
    }

    private sealed class Compilers : ILoadedCompilerEnder
    {
        public string? Reason { get; init; }
        public bool TakesLong { get; init; }
        public Exception? Failure { get; init; }
        public List<string> Asked { get; } = [];

        public string? End(string notePath, Action<RunningProcess> waits)
        {
            Asked.Add(notePath);
            if (TakesLong) waits(new(7, default, "nwc"));
            return Failure is null ? Reason : throw Failure;
        }
    }

    private sealed class RecordingBuildEngine : IBuildEngine
    {
        public List<BuildErrorEventArgs> Errors { get; } = [];

        public bool ContinueOnError => false;

        public int LineNumberOfTaskNode => 0;

        public int ColumnNumberOfTaskNode => 0;

        public string ProjectFileOfTaskNode => string.Empty;

        public bool BuildProjectFile(string projectFileName, string[] targetNames, IDictionary globalProperties, IDictionary targetOutputs) => throw new NotSupportedException();

        public void LogCustomEvent(CustomBuildEventArgs e)
        {
        }

        public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e);

        public List<BuildMessageEventArgs> Messages { get; } = [];

        public void LogMessageEvent(BuildMessageEventArgs e) => Messages.Add(e);

        public void LogWarningEvent(BuildWarningEventArgs e)
        {
        }
    }
}
