// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

// A compile that was patched from the kept one leaves the files that it did not change, and they are of it from then on.
public sealed class CarriedUnitFileTests : IDisposable
{
    private readonly string _location = Directory.CreateTempSubdirectory("netwasm-carried-").FullName;
    private readonly List<string> _written = [];
    private readonly UnitKeptCompile _last = new([1, 2], [3], [new byte[] { 4, 5 }], [6]) { Compile = Guid.NewGuid(), TypeSymbols = [7], MethodSymbols = [8], Units = Guid.NewGuid(), Analyzed = Guid.NewGuid() };
    private readonly UnitKeptCompile _next;

    public CarriedUnitFileTests()
    {
        _next = _last with { Module = [9], Facts = [10], Compile = Guid.NewGuid(), Carried = new(_last.Compile, TypeSymbols: true, MethodSymbols: true) };
        Commit(_last);
        _written.Clear();
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void OnlyWhatChangedIsWritten(bool types, bool methods)
    {
        var next = _next with { Carried = new(_last.Compile, types, methods), TypeSymbols = types ? [7] : [17], MethodSymbols = methods ? [8] : [18, 19] };

        Commit(next);

        Assert.Equal(((string[])["module.wasm", types ? "" : "type-symbols.bin", methods ? "" : "method-symbols.bin", "facts.bin"]).Where(static name => name.Length > 0), _written);
        AssertKept(next);
        AssertSameAsWrittenWhole(next);
    }

    [Fact]
    public void AfterManyEditsTheFilesAreThoseOfTheLast()
    {
        var kept = _next;
        for (byte edit = 0; edit < 5; edit++)
        {
            Commit(kept);
            AssertKept(kept);
            kept = kept with { Module = [edit], Compile = Guid.NewGuid(), Carried = kept.Carried! with { Compile = kept.Compile } };
        }
    }

    // Of another compile, too short for a stamp, or gone: then the file is written as before.
    [Theory]
    [InlineData("other")]
    [InlineData("short")]
    [InlineData("gone")]
    public void AFileThatIsNotTheLastCompilesIsWritten(string state)
    {
        foreach (var path in (string[])[UnitStoreFiles.FunctionIndicesPath(_location), UnitStoreFiles.PlansPath(_location), UnitStoreFiles.TypeSymbolsPath(_location), UnitStoreFiles.MethodSymbolsPath(_location)])
        {
            if (state == "gone") File.Delete(path);
            else File.WriteAllBytes(path, new byte[state == "short" ? UnitCompileStamp.Size - 1 : 40]);
        }

        Commit(_next);

        Assert.Equal(["module.wasm", "functions.bin", "plans.bin", "type-symbols.bin", "method-symbols.bin", "facts.bin"], _written);
        AssertKept(_next);
        AssertSameAsWrittenWhole(_next);
    }

    // A loaded compiler does not hold the bytes of the plans.
    [Fact]
    public void PlansThatCannotBeStampedAreReadBack()
    {
        Commit(_next with { Plans = [] }, new Unstamped());
        AssertKept(_next);

        // Those there are of the compile before now.
        Assert.Throws<IOException>(() => Commit(_next with { Plans = [], Compile = Guid.NewGuid() }, new Unstamped()));
        Assert.Null(Loader.Load(_location));
    }

    // Stopped while a stamp is written, or between two of them.
    [Fact]
    public void AStoppedCommitLeavesNoCompile()
    {
        var facts = File.ReadAllBytes(UnitStoreFiles.FactsPath(_location));
        foreach (var stopped in Enumerable.Range(0, 4))
        {
            Commit(_last);
            Assert.Throws<IOException>(() => Commit(_next, new Stopping(stopped)));
            Assert.Null(Loader.Load(_location));

            // Nor if the disk still had the facts of the last compile.
            File.WriteAllBytes(UnitStoreFiles.FactsPath(_location), facts);
            Assert.Null(Loader.Load(_location));
        }

        Commit(_last);
        using (var plans = new FileStream(UnitStoreFiles.PlansPath(_location), FileMode.Open))
        {
            plans.Seek(-UnitCompileStamp.Size, SeekOrigin.End);
            plans.Write(_next.Compile.ToByteArray().AsSpan(0, 8));
        }
        Assert.Null(Loader.Load(_location));
        Commit(_next);
        AssertKept(_next);
    }

    [Fact]
    public void AFolderIsNoFile()
    {
        Assert.False(new UnitFileRestamper().Restamp(_location, _last.Compile, _next.Compile));
        Assert.Throws<ArgumentException>("path", () => new UnitFileRestamper().Restamp("", _last.Compile, _next.Compile));
    }

    public void Dispose() => Directory.Delete(_location, recursive: true);

    private static FileUnitKeptCompileLoader Loader => new(new UnitFilePieceReader(UnitPlanRoom.PieceLength), new UnitStampedFileReader());

    private void AssertKept(UnitKeptCompile expected)
    {
        var kept = Loader.Load(_location)!;
        Assert.Equal(expected.Compile, kept.Compile);
        Assert.Equal((expected.Units, expected.Analyzed), (kept.Units, kept.Analyzed));
        Assert.Equal(expected.Module, kept.Module);
        Assert.Equal(expected.FunctionIndices, kept.FunctionIndices);
        Assert.Equal([4, 5], kept.Plans.SelectMany(static piece => piece.ToArray()));
        Assert.Equal(expected.TypeSymbols, kept.TypeSymbols);
        Assert.Equal(expected.MethodSymbols, kept.MethodSymbols);
        Assert.Equal(expected.Facts, kept.Facts);
    }

    private void AssertSameAsWrittenWhole(UnitKeptCompile kept)
    {
        var carried = Files();
        Commit(kept with { Carried = null });
        Assert.Equal(carried, Files());
    }

    private Dictionary<string, string> Files() => Directory.GetFiles(UnitStoreFiles.Directory(_location)).ToDictionary(static path => Path.GetFileName(path), static path => Convert.ToHexString(File.ReadAllBytes(path)));

    private void Commit(UnitKeptCompile kept, IUnitFileRestamper? stamps = null) =>
        new FileUnitKeptCompileCommitter(new FileUnitKeptCompileInvalidator(new UnitFileDeleter()), new Writer(_written), stamps ?? new UnitFileRestamper(),
            new FileUnitKeptPlanLoader(new UnitFilePieceReader(UnitPlanRoom.PieceLength)), new UnitFileDeleter(), new UnitFolderCreator()).Commit(_location, kept);

    private sealed class Writer(List<string> written) : IUnitFileWriter
    {
        public void Write(string path, Action<Stream> write)
        {
            written.Add(Path.GetFileName(path));
            new UnitFileWriter().Write(path, write);
        }
    }

    private sealed class Unstamped : IUnitFileRestamper
    {
        public bool Restamp(string path, Guid from, Guid to) => false;
    }

    private sealed class Stopping(int after) : IUnitFileRestamper
    {
        private int _stamped;

        public bool Restamp(string path, Guid from, Guid to) =>
            _stamped++ < after ? new UnitFileRestamper().Restamp(path, from, to) : throw new IOException("stopped");
    }
}
