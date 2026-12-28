// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class EditCliCommandTests
{
    private const string Name = "0123456789abcdef0123456789abcdef";
    private static readonly string[] Edit =
        ["App.dll", "-out:app.wasm", "-loadpatch+", "-editfolder:edits", $"-edit:{Name}", "-loadedcompiler:note", "-loadedcompilerserver:server"];
    private static readonly string OfTheEdits = Path.Combine("edits", "nwc.lock"), OfTheProject = Path.GetFullPath("nwc.lock");
    private readonly LockGuardFactory _guards = new();
    private readonly World _world = new();

    [Theory]
    [InlineData("App.dll", "-out:app.wasm", "-loadpatch+", "-editfolder:edits", "-loadedcompiler:note", "-loadedcompilerserver:server")]
    [InlineData("App.dll", "-out:app.wasm", "-loadpatch+", "-editfolder:edits", $"-edit:{Name}")]
    public void AnyOtherCompileIsABuilds(params string[] arguments)
    {
        _world.ExitCode = 5;

        Assert.Equal(5, Run(arguments));

        Assert.Equal(["build"], _world.Did);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, EditCliCommand.NotKept)]
    public void NobodyElseCompilesAnEditMeanwhile(bool isKept, int exitCode)
    {
        _world.IsKept = isKept;

        Assert.Equal(exitCode, Run(Edit));

        Assert.Equal([$"lock {OfTheEdits} 10", $"lock {OfTheProject} 1", "edit note server", "unlock", "unlock"], _world.Did);
    }

    [Fact]
    public void WhereAnotherStillDoesABuildIsNeeded()
    {
        _world.Locked.Add(OfTheEdits);

        Assert.Equal(EditCliCommand.NotKept, Run(Edit));

        Assert.Equal([$"lock {OfTheEdits} 10"], _world.Did);
    }

    // It took the project over from a loaded compiler.
    [Fact]
    public void NoEditIsCompiledBesideABuild()
    {
        _world.Locked.Add(OfTheProject);

        Assert.Equal(EditCliCommand.NotKept, Run(Edit));

        Assert.Equal([$"lock {OfTheEdits} 10", $"lock {OfTheProject} 1", "unlock"], _world.Did);
    }

    // Whether somebody has it is not known, so nothing is compiled.
    [Theory]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(DirectoryNotFoundException))]
    public void WhereItsLockIsRefusedABuildIsNeeded(Type refusal)
    {
        _world.Refusal = (Exception)Activator.CreateInstance(refusal)!;

        Assert.Equal(EditCliCommand.NotKept, Run(Edit));

        Assert.Single(_world.Did);
    }

    // A build has a new file at the place of the one that is locked, and the project's files.
    [Fact]
    public void WritesNothingOnceItsLockIsGone()
    {
        _world.IsKept = true;
        _world.Does = guard =>
        {
            guard.Check();
            _world.Holds = false;
            guard.Check();
        };

        Assert.Equal(EditCliCommand.NotKept, Run(Edit));

        Assert.Equal("unlock", _world.Did[^1]);
    }

    [Theory]
    [InlineData("-diagnostictrace:obj/trace")]
    [InlineData("-diagnosticlog:obj/log")]
    public void ACompileThatWritesDiagnosticsIsABuilds(string option)
    {
        Assert.Equal(EditCliCommand.NotKept, Run([.. Edit, option]));

        Assert.Empty(_world.Did);
    }

    [Fact]
    public void NeedsTheServersFile()
    {
        var error = Assert.ThrowsAny<Exception>(() => Run(Edit[..^1]));

        Assert.Contains("-loadedcompiler needs -loadedcompilerserver", error.Message, StringComparison.Ordinal);
        Assert.Empty(_world.Did);
    }

    [Fact]
    public void IsTheCompileCommand()
    {
        Assert.Equal((_world.Name, _world.Options), (Command().Name, Command().Options));
        Assert.Throws<ArgumentNullException>("arguments", () => Command().Run(null!));
        Assert.Throws<ArgumentNullException>("builds", () => new EditCliCommand(null!, _world, _guards, _world));
        Assert.Throws<ArgumentNullException>("locks", () => new EditCliCommand(_world, null!, _guards, _world));
        Assert.Throws<ArgumentNullException>("edits", () => new EditCliCommand(_world, _world, _guards, null!));
        Assert.Throws<ArgumentNullException>("guards", () => new EditCliCommand(_world, _world, null!, _world));
        Assert.Throws<ArgumentNullException>("taken", () => _guards.Create(null!));
    }

    private int Run(params string[] arguments) => Command().Run(NwcTestArguments.Read(CompileCliOptions.Names, arguments));

    private EditCliCommand Command() => new(_world, _world, _guards, _world);

    private sealed class World : ICompilerCliCommand, IFileLocker, IEditCompiler
    {
        public int ExitCode { get; set; }
        public List<string> Locked { get; } = [];
        public Exception? Refusal { get; set; }
        public bool Holds { get; set; } = true;
        public bool IsKept { get; set; }
        public Action<IProjectFilesGuard> Does { get; set; } = static guard => guard.Check();
        public List<string> Did { get; } = [];

        public string Name => "";

        public FrozenSet<string> Options => CompileCliOptions.Names;

        public int Run(NwcArguments arguments)
        {
            Did.Add("build");
            return ExitCode;
        }

        public IFileLock? Lock(string path, TimeSpan limit)
        {
            Did.Add($"lock {path} {limit.TotalSeconds}");
            if (Refusal is not null) throw Refusal;
            return Locked.Contains(path) ? null : new Taken(this);
        }

        public bool Compile(NwcArguments arguments, string notePath, string serverPath, IProjectFilesGuard guard)
        {
            Did.Add($"edit {notePath} {serverPath}");
            Does(guard);
            return IsKept;
        }
    }

    private sealed class Taken(World world) : IFileLock
    {
        public bool Holds() => world.Holds;

        public void Dispose() => world.Did.Add("unlock");
    }
}
