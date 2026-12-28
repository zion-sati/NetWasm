// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class LoadedCompilerStarterTests : IDisposable
{
    private static readonly CompilerProgram Nwc = new("/tools/nwc", [], "/tools", "/project");
    private const long Gigabyte = 1024L * 1024 * 1024;
    private static readonly RunningProcess Started = new(7, new DateTime(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc), "/tools/nwc");
    private readonly string _folder = WorkingFolders.NameOf(Directory.CreateTempSubdirectory("nwc-start-").FullName);
    private readonly World _world = new();

    [Fact]
    public void StartsOneForTheSameCompile()
    {
        Start();

        var start = JsonSerializer.Deserialize(_world.Input!, LoadedCompilerStartJsonContext.Default.LoadedCompilerStart)!;
        Assert.Equal(("stay", "note", "server"), (_world.Argument, start.NotePath, start.ServerPath));
        Assert.Equal(["-out:app.wasm", "App.dll"], start.Arguments);
        Assert.Equal((Nwc.Path, Nwc.Folder, Nwc.WorkingFolder), (start.Program.Path, start.Program.Folder, start.Program.WorkingFolder));
        Assert.Empty(start.Program.Arguments);
        Assert.Matches("^[0-9a-f]{32}$", start.Name);
        Assert.Equal(("note", new LoadedCompilerNote(start.Name, Started)), _world.Written);
    }

    [Fact]
    public void EachHasANameOfItsOwn()
    {
        Start();
        var first = _world.Written!.Value.Note.Name;
        Start();

        Assert.NotEqual(first, _world.Written.Value.Note.Name);
    }

    // It could not be called, and each build would start another.
    [Fact]
    public void AMachineThatCannotNameItsPipeHasNone()
    {
        _world.Fits = false;
        Start();

        Assert.Null(_world.Input);
        Assert.Null(_world.Written);
    }

    [Fact]
    public void AMachineWithoutRoomHasNone()
    {
        _world.HasRoom = false;
        Start();

        Assert.Null(_world.Input);
    }

    // As machines with 8 GB, 8 GB of which graphics take some, and 64 GB say it.
    [Theory]
    [InlineData(8_584_425_472, 2 * Gigabyte, true)]
    [InlineData(7 * Gigabyte, 2 * Gigabyte, true)]
    [InlineData(7 * Gigabyte - 1, 7 * Gigabyte - 1, false)]
    [InlineData(8_584_425_472, 2 * Gigabyte - 1, false)]
    [InlineData(64 * Gigabyte, 7 * Gigabyte, false)]
    [InlineData(64 * Gigabyte, 8 * Gigabyte, true)]
    public void OneThatStartsHasRoomToStay(long total, long free, bool hasRoom)
    {
        _world.Memory = new(total, free);

        Assert.Equal(hasRoom, new MemoryRoomChecker(_world).Check());
        if (hasRoom) Assert.False(new MemoryShortCondition(new World { Memory = new(total, free - Gigabyte) }).Holds());
        Assert.Throws<ArgumentNullException>("memory", () => new MemoryRoomChecker(null!));
    }

    [Fact]
    public void OneThatDoesNotStartIsNotNamed()
    {
        _world.Process = null;

        Start();

        Assert.Null(_world.Written);
    }

    // Whoever builds with other rights has to know of the process. Its name lets nobody else talk to it.
    [Fact]
    public void EverybodyReadsTheFile()
    {
        var path = Path.Combine(_folder, "loaded-compiler.json");
        var note = new LoadedCompilerNote("0123456789abcdef0123456789abcdef", Started);
        File.WriteAllText(path, "older");

        new LoadedCompilerNoteWriter().Write(path, note);

        Assert.Equal(note, RunningProcesses.Notes.Read(path));
        Assert.Equal([path], Directory.GetFiles(_folder));
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead, File.GetUnixFileMode(path));
    }

    [Fact]
    public void NoFolderIsMadeForTheFile()
    {
        var folder = Path.Combine(_folder, "gone");

        new LoadedCompilerNoteWriter().Write(Path.Combine(folder, "note"), new("0123456789abcdef0123456789abcdef", Started));

        Assert.False(Directory.Exists(folder));
        Assert.Throws<ArgumentException>("path", () => new LoadedCompilerNoteWriter().Write("", null!));
        Assert.Throws<ArgumentNullException>("note", () => new LoadedCompilerNoteWriter().Write("note", null!));
    }

    [Fact]
    public void GivesAProcessItsInputAndLeavesIt()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Needs a shell.");
        // It is still there when the starter looks who it is. The sh of macOS starts bash in its place.
        var copy = Path.Combine(_folder, "copy");
        File.Copy(OperatingSystem.IsMacOS() ? "/bin/bash" : "/bin/sh", copy);
        var program = new CompilerProgram(copy, ["-c", "cat > got; echo \"$1 $2 $PWD\" >> got; mv got done; sleep 5", "sh"], _folder, _folder);

        _world.Placed = program;
        var started = new ProcessStarter(Nwc with { WorkingFolder = _folder }, _world, RunningProcesses.Reader).Start("stay", "one\n");
        Assert.True(_world.Released);

        var done = Path.Combine(_folder, "done");
        Assert.True(SpinWait.SpinUntil(() => File.Exists(done), TimeSpan.FromSeconds(30)));
        Assert.Equal(["one", $"stay -nologo {_folder}"], File.ReadAllLines(done));
        // The placed program is the one that runs.
        Assert.Equal(copy, RunningProcesses.Reader.Read(started!.Id)!.Program);
    }

    // The build that starts one has succeeded.
    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(NotSupportedException))]
    [InlineData(typeof(InvalidOperationException))]
    public void AnErrorWhileItStartsIsToldAndFailsNothing(Type error)
    {
        _world.PlaceFails = (Exception)Activator.CreateInstance(error, "no copy")!;
        var starter = new LoadedCompilerStarter(Nwc, _world, _world, new ProcessStarter(Nwc, _world, RunningProcesses.Reader), _world);
        var console = new RecordingConsole();

        new OptionalLoadedCompilerStarter(starter, console).Start(Compile(), "note", "server");

        Assert.Equal(["NetWasm: No compiler stays loaded for the next edit: no copy"], console.Lines);
        Assert.Null(_world.Written);
        Assert.Throws<ArgumentNullException>("starter", () => new OptionalLoadedCompilerStarter(null!, console));
        Assert.Throws<ArgumentNullException>("console", () => new OptionalLoadedCompilerStarter(starter, null!));
    }

    [Fact]
    public void EveryBuildHasTheStarterThatFailsNothing()
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().AddNetWasmCompilerCli(new RecordingConsole()).BuildServiceProvider();

        Assert.IsType<OptionalLoadedCompilerStarter>(services.GetRequiredService<ILoadedCompilerStarter>());
    }

    // Windows has no copy of it, for example.
    [Fact]
    public void AProgramThatHasNoPlaceStartsNothing()
    {
        Assert.Null(new ProcessStarter(new("/bin/sh", [], _folder, _folder), _world, RunningProcesses.Reader).Start("stay", ""));
        Assert.Throws<ArgumentNullException>("program", () => new OwnProgramPlacer().Place(null!));
        Assert.Throws<ArgumentNullException>("program", () => new PlacedProgram(null!, null));
    }

    // A company's rules may forbid the programs of that folder.
    [Fact]
    public void AProgramThatMayNotRunIsTold()
    {
        var starter = new ProcessStarter(new(Path.Combine(_folder, "absent"), [], _folder, _folder), new OwnProgramPlacer(), RunningProcesses.Reader);

        var console = new RecordingConsole();

        new OptionalLoadedCompilerStarter(new LoadedCompilerStarter(Nwc, _world, _world, starter, _world), console).Start(Compile(), "note", "server");

        Assert.StartsWith("NetWasm: No compiler stays loaded for the next edit: ", Assert.Single(console.Lines), StringComparison.Ordinal);
        Assert.Null(_world.Written);
        Assert.Throws<ArgumentException>("argument", () => starter.Start("", ""));
        Assert.Throws<ArgumentNullException>("input", () => starter.Start("stay", null!));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("program", () => new LoadedCompilerStarter(null!, _world, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("memory", () => new LoadedCompilerStarter(Nwc, null!, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("names", () => new LoadedCompilerStarter(Nwc, _world, null!, _world, _world));
        Assert.Throws<ArgumentNullException>("processes", () => new LoadedCompilerStarter(Nwc, _world, _world, null!, _world));
        Assert.Throws<ArgumentNullException>("notes", () => new LoadedCompilerStarter(Nwc, _world, _world, _world, null!));
        Assert.Throws<ArgumentNullException>("arguments", () => new LoadedCompilerStarter(Nwc, _world, _world, _world, _world).Start(null!, "note", "server"));
        Assert.Throws<ArgumentNullException>("program", () => new ProcessStarter(null!, _world, RunningProcesses.Reader));
        Assert.Throws<ArgumentNullException>("processes", () => new ProcessStarter(Nwc, _world, null!));
        Assert.Throws<ArgumentNullException>("programs", () => new ProcessStarter(Nwc, null!, RunningProcesses.Reader));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private void Start() => new LoadedCompilerStarter(Nwc, _world, _world, _world, _world).Start(Compile(), "note", "server");

    private static NwcArguments Compile() =>
        NwcTestArguments.Read(CompileCliOptions.Names, "App.dll", "-out:app.wasm", "-loadedcompiler:note", "-loadedcompilerserver:server", "-loadpatch+");

    private sealed class World : IMachineMemoryReader, IMemoryRoomChecker, IPipeNameChecker, IProcessStarter, ILoadedCompilerNoteWriter, IProgramPlacer, IDisposable
    {
        public CompilerProgram? Placed { get; set; }
        public Exception? PlaceFails { get; set; }
        public bool Released { get; private set; }
        public MachineMemory Memory { get; set; }
        public bool HasRoom { get; set; } = true;
        public bool Fits { get; set; } = true;
        public RunningProcess? Process { get; set; } = Started;
        public string? Argument { get; private set; }
        public string? Input { get; private set; }
        public (string Path, LoadedCompilerNote Note)? Written { get; private set; }

        MachineMemory IMachineMemoryReader.Read() => Memory;

        public PlacedProgram? Place(CompilerProgram program) => PlaceFails is not null ? throw PlaceFails : Placed is null ? null : new(Placed, this);

        public void Dispose() => Released = true;

        bool IMemoryRoomChecker.Check() => HasRoom;

        bool IPipeNameChecker.Check(string name) => name.Length == LoadedCompilerNote.NameLength && Fits;

        RunningProcess? IProcessStarter.Start(string argument, string input)
        {
            (Argument, Input) = (argument, input);
            return Process;
        }

        void ILoadedCompilerNoteWriter.Write(string path, LoadedCompilerNote note) => Written = (path, note);
    }
}
