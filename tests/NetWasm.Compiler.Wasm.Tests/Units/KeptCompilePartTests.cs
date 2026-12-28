// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

// Parts of a kept compile that are read alone.
public sealed class KeptCompilePartTests : IDisposable
{
    private readonly string _location = Directory.CreateTempSubdirectory("netwasm-kept-part-").FullName;
    private readonly UnitKeptCompile _kept = new([1, 2], [], [new byte[] { 3, 4 }, new byte[] { 5 }], [6]) { Compile = Guid.NewGuid(), Units = Guid.NewGuid(), Analyzed = Guid.NewGuid() };

    [Fact]
    public void ReadsWhichCompileIsKept()
    {
        var ids = new KeptCompileIdReader();
        Assert.Null(ids.Read(_location));

        Commit();
        Assert.Equal(_kept.Compile, ids.Read(_location));

        // The facts go first when a compile is replaced, so there is none until the next one is whole.
        File.Delete(UnitStoreFiles.FactsPath(_location));
        Assert.Null(ids.Read(_location));

        File.WriteAllBytes(UnitStoreFiles.FactsPath(_location), new byte[UnitCompileStamp.Size - 1]);
        Assert.Null(ids.Read(_location));
    }

    [Fact]
    public void ReadsThePlansOfThatCompileAlone()
    {
        var plans = new FileUnitKeptPlanLoader(new UnitFilePieceReader(2));
        Commit();

        Assert.Equal([3, 4, 5], plans.Load(_location, _kept.Compile).SelectMany(static piece => piece.ToArray()));
        Assert.Empty(plans.Load(_location, Guid.NewGuid()));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("pieces", () => new FileUnitKeptPlanLoader(null!));
        Assert.Throws<ArgumentException>("location", () => new FileUnitKeptPlanLoader(new UnitFilePieceReader(2)).Load("", default));
        Assert.Throws<ArgumentException>("location", () => new KeptCompileIdReader().Read(""));
    }

    public void Dispose() => Directory.Delete(_location, recursive: true);

    private void Commit() => new FileUnitKeptCompileCommitter(new FileUnitKeptCompileInvalidator(new UnitFileDeleter()), new UnitFileWriter(), new UnitFileRestamper(), new FileUnitKeptPlanLoader(new UnitFilePieceReader(UnitPlanRoom.PieceLength)), new UnitFileDeleter(), new UnitFolderCreator())
        .Commit(_location, _kept);
}
