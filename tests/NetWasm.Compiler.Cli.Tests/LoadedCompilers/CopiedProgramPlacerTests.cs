// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.ProgramCopies;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

// Windows alone uses it, but nothing in it needs Windows.
public sealed class CopiedProgramPlacerTests : IDisposable
{
    private readonly World _world = new();
    private readonly string _root = Directory.CreateTempSubdirectory("netwasm-placer-").FullName;
    private readonly CompilerProgram _program;

    public CopiedProgramPlacerTests()
    {
        var tools = Directory.CreateDirectory(Path.Combine(_root, "tools")).FullName;
        _program = new(Path.Combine(tools, "nwc.exe"), [], tools, "/project");
        File.WriteAllText(_program.Path, "nwc");
    }

    private string Copies => Path.Combine(_root, "user", "NetWasm", "nwc");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void StartsACopyThatIsHeld()
    {
        File.WriteAllText(Path.Combine(_program.Folder, "native.dll"), "native");
        File.WriteAllText(Path.Combine(_program.Folder, "node.exe"), "other");
        var placed = Place(_program)!;

        var folder = placed.Program.Folder;
        Assert.Equal((Copies, true), (Path.GetDirectoryName(folder), new CopyName(Path.GetFileName(folder)).IsFolder));
        Assert.Equal(_program with { Path = Path.Combine(folder, "nwc.exe"), Folder = folder }, placed.Program);
        Assert.Equal(["make " + folder, "copy nwc.exe to " + folder, "copy native.dll to " + folder, $"remove all of {Copies} without nwc.exe in use but {Path.GetFileName(folder)}"], _world.Did);
        placed.Dispose();
        Assert.Equal("release", _world.Did[^1]);
    }

    // Each version has one, and so has one that was replaced in its place.
    [Fact]
    public void AnotherProgramHasAnotherCopy()
    {
        var first = Place(_program)!.Program.Folder;
        Assert.Equal(first, Place(_program)!.Program.Folder);
        // The project it works for makes no difference.
        Assert.Equal(first, Place(_program with { WorkingFolder = "/other" })!.Program.Folder);

        File.SetLastWriteTimeUtc(_program.Path, new DateTime(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc));
        var later = Place(_program)!.Program.Folder;
        File.WriteAllText(_program.Path, "nwc 2");
        File.SetLastWriteTimeUtc(_program.Path, new DateTime(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc));

        Assert.Equal(3, new[] { first, later, Place(_program)!.Program.Folder }.Distinct().Count());
    }

    [Fact]
    public void WithoutAFolderNothingStarts()
    {
        _world.Makes = false;
        Assert.Null(Place(_program));
        Assert.Single(_world.Did);
    }

    // It would never be used. The next build makes a new one.
    [Fact]
    public void ACopyThatDiffersIsRemovedAndTold()
    {
        _world.Copies = false;

        Assert.Contains(_program.Path, Assert.Throws<InvalidOperationException>(() => Place(_program)).Message, StringComparison.Ordinal);

        Assert.Equal($"remove all of {Copies} without nwc.exe in use but ", _world.Did[^1]);
        Assert.DoesNotContain("release", _world.Did);
    }

    // Another build may have put it there just now and not hold it yet.
    [Fact]
    public void ACopyInUseIsNotRemoved()
    {
        _world.CopyFails = new IOException("in use");

        Assert.Same(_world.CopyFails, Assert.Throws<IOException>(() => Place(_program)));

        Assert.DoesNotContain(_world.Did, static done => done.StartsWith("remove", StringComparison.Ordinal));
    }

    [Fact]
    public void AnErrorWhileOldCopiesAreRemovedHoldsNothing()
    {
        _world.RemoveFails = new IOException("busy");

        Assert.Same(_world.RemoveFails, Assert.Throws<IOException>(() => Place(_program)));
        Assert.Equal("release", _world.Did[^1]);
    }

    // `dotnet nwc.dll`: .NET's program is in no package.
    [Fact]
    public void ANwcThatDotnetRunsIsNotCopied()
    {
        var program = _program with { Arguments = ["nwc.dll"] };

        Assert.Same(program, Place(program)!.Program);
        Assert.Empty(_world.Did);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var digests = new TextListDigester();
        Assert.Throws<ArgumentNullException>("userFolder", () => new CopiedProgramPlacer(null!, digests, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("digests", () => new CopiedProgramPlacer("", null!, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("folders", () => new CopiedProgramPlacer("", digests, null!, _world, _world));
        Assert.Throws<ArgumentNullException>("copier", () => new CopiedProgramPlacer("", digests, _world, null!, _world));
        Assert.Throws<ArgumentNullException>("unused", () => new CopiedProgramPlacer("", digests, _world, _world, null!));
        Assert.Throws<ArgumentNullException>("program", () => Place(null!));
    }

    private PlacedProgram? Place(CompilerProgram program) =>
        new CopiedProgramPlacer(Path.Combine(_root, "user"), new TextListDigester(), _world, _world, _world).Place(program);

    private sealed class World : IUserFolderMaker, ICheckedCopier, IUnusedCopyRemover, IDisposable
    {
        public List<string> Did { get; } = [];

        public bool Makes { get; set; } = true;

        public bool Copies { get; set; } = true;

        public bool Make(string folder)
        {
            Did.Add("make " + folder);
            return Makes;
        }

        public IDisposable? Copy(IReadOnlyList<CopiedFile> files, string folder)
        {
            Assert.All(files, static file => Assert.True(File.Exists(file.Source)));
            Did.AddRange(files.Select(file => $"copy {file.Name} to {folder}"));
            if (CopyFails is not null) throw CopyFails;
            return Copies ? this : null;
        }

        public Exception? CopyFails { get; set; }

        public Exception? RemoveFails { get; set; }

        public void Remove(string parent, string first, string? except)
        {
            Did.Add($"remove all of {parent} without {first} in use but {except}");
            if (RemoveFails is not null) throw RemoveFails;
        }

        public void Dispose() => Did.Add("release");
    }
}
