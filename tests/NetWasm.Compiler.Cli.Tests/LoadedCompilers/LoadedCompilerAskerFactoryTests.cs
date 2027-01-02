// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class LoadedCompilerAskerFactoryTests
{
    private static readonly CompilerProgram Program = new("nwc", [], "", "");
    private static readonly LoadedCompilerNote Loaded = new("0123456789abcdef0123456789abcdef", new(7, DateTime.UnixEpoch, "nwc"));
    private readonly World _world = new();

    [Fact]
    public void AsksThroughTheCallerAndNoticesOneThatIsLost()
    {
        var asker = new LoadedCompilerAskerFactory(Program, _world, _world, _world, _world, _world, _world).Create(_world);

        var reply = asker.Ask(NwcTestArguments.Read(CompileCliOptions.Names, ["App.dll", "-out:app.wasm", "-loadedcompiler:note", "-loadedcompilerserver:server"]), "note");

        Assert.Null(reply.Answer);
        Assert.Equal([LostCompilerNoticer.Reason], _world.Reasons);
    }

    [Fact]
    public void NeedsAllItsParts()
    {
        Assert.Throws<ArgumentNullException>("program", () => new LoadedCompilerAskerFactory(null!, _world, _world, _world, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("versions", () => new LoadedCompilerAskerFactory(Program, null!, _world, _world, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("takeovers", () => new LoadedCompilerAskerFactory(Program, _world, null!, _world, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("notes", () => new LoadedCompilerAskerFactory(Program, _world, _world, null!, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("processes", () => new LoadedCompilerAskerFactory(Program, _world, _world, _world, null!, _world, _world));
        Assert.Throws<ArgumentNullException>("servers", () => new LoadedCompilerAskerFactory(Program, _world, _world, _world, _world, null!, _world));
        Assert.Throws<ArgumentNullException>("reasons", () => new LoadedCompilerAskerFactory(Program, _world, _world, _world, _world, _world, null!));
        Assert.Throws<ArgumentNullException>("caller", () => new LoadedCompilerAskerFactory(Program, _world, _world, _world, _world, _world, _world).Create(null!));
    }

    // The generated code of a project that references the compiler names the arguments of a generic service, so an internal one breaks the
    // build of the packages.
    [Fact]
    public void NoGenericServiceNamesAnInternalType()
    {
        var services = new ServiceCollection().AddNetWasmCompiler().AddNetWasmCompilerCli(new RecordingConsole());

        Assert.Equal([], services.Select(static service => service.ServiceType).Where(static type => type.IsGenericType && !type.IsVisible).Select(static type => type.ToString()));
    }

    // Its process ends while it is asked.
    private sealed class World : ILoadedCompilerNoteReader, ILoadedCompilerVersionReader, ILoadedCompilerCaller, ITakeoverChecker, IRunningProcessReader, IDevelopmentServerFinder, IEndReasonWriter
    {
        private bool _isGone;

        public List<string> Reasons { get; } = [];

        public LoadedCompilerNote? Read(string path) => Loaded;

        public RunningProcess? Read(int id) => _isGone ? null : Loaded.Process;

        public LoadedCompilerVersions Read(CompilerProgram program, NwcArguments arguments) => new("compiler", "command line", "environment");

        public bool IsTakenOver(LoadedCompilerNote asked, string notePath) => false;

        public bool Runs(string serverPath) => true;

        public void Write(string notePath, string reason) => Reasons.Add(reason);

        public LoadedCompilerAnswer? Call(LoadedCompilerNote compiler, LoadedCompilerRequest request, TimeSpan accepts, TimeSpan answers)
        {
            _isGone = true;
            return null;
        }
    }
}
