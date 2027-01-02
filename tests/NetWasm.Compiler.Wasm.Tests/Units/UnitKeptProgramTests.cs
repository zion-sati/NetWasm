// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class UnitKeptProgramTests : IDisposable
{
    private static readonly FileUnitKeptCompileInvalidator Facts = new(new UnitFileDeleter());
    private static readonly (Guid First, Guid Second) Compiles = (Guid.NewGuid(), Guid.NewGuid());

    private readonly string _location = Path.Combine(Path.GetTempPath(), "netwasm-program-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_location)) Directory.Delete(_location, recursive: true);
    }

    [Fact]
    public void FilesKeepTheProgramUntilACompileBringsAnother() => AssertKept(
        new FileUnitKeptProgramLoader(new UnitFilePieceReader(UnitPlanRoom.PieceLength)),
        kept => new FileUnitKeptCompileCommitter(Facts, new UnitFileWriter(), new UnitFileRestamper(), new FileUnitKeptPlanLoader(new UnitFilePieceReader(UnitPlanRoom.PieceLength)), new UnitFileDeleter(), new UnitFolderCreator()).Commit(_location, kept),
        () => new FileUnitKeptCompileRemover(Facts, new UnitFileDeleter()).Remove(_location));

    [Fact]
    public void MemoryKeepsTheProgramUntilACompileBringsAnother()
    {
        var memory = new UnitStoreMemory();
        AssertKept(new MemoryUnitKeptProgramLoader(memory), kept => memory.Keep(_location, kept), () => memory.Forget(_location));
    }

    [Fact]
    public void AProgramThatCannotBeReadIsNone()
    {
        foreach (var failure in (Exception[])[new IOException(), new UnauthorizedAccessException()])
            Assert.Empty(new FileUnitKeptProgramLoader(new FailingReader(failure)).Load(_location, default));
        Assert.Throws<InvalidOperationException>(() => new FileUnitKeptProgramLoader(new FailingReader(new InvalidOperationException())).Load(_location, default));
    }

    [Fact]
    public void WhatIsMissingIsNamed()
    {
        Assert.Throws<ArgumentNullException>("pieces", () => new FileUnitKeptProgramLoader(null!));
        Assert.Throws<ArgumentNullException>("location", () => new FileUnitKeptProgramLoader(new FailingReader(new IOException())).Load(null!, default));
        Assert.Throws<ArgumentNullException>("location", () => new MemoryUnitKeptProgramLoader(new UnitStoreMemory()).Load(null!, default));
    }

    private void AssertKept(IUnitKeptProgramLoader loader, Action<UnitKeptCompile> commit, Action remove)
    {
        Assert.Empty(Load(Compiles.First));

        commit(Compile(Compiles.First, Compiles.First, [new byte[] { 1, 2 }, new byte[] { 3 }]));
        Assert.Equal([1, 2, 3], Load(Compiles.First));

        // A compile served from the last one leaves its program, which is still the last one's.
        commit(Compile(Compiles.Second, Compiles.First, default));
        Assert.Equal([1, 2, 3], Load(Compiles.First));
        Assert.Empty(Load(Compiles.Second));

        // Another that keeps none leaves no older one's.
        commit(Compile(Compiles.Second, Compiles.Second, []));
        Assert.Empty(Load(Compiles.First));
        Assert.Empty(Load(Compiles.Second));

        commit(Compile(Compiles.First, Compiles.First, [new byte[] { 4 }]));
        remove();
        Assert.Empty(Load(Compiles.First));

        commit(Compile(Compiles.First, Compiles.First, default));
        Assert.Empty(Load(Compiles.First));

        byte[] Load(Guid analyzed) => [.. loader.Load(_location, analyzed).SelectMany(static piece => piece.ToArray())];
    }

    private static UnitKeptCompile Compile(Guid compile, Guid analyzed, ImmutableArray<ReadOnlyMemory<byte>> program) =>
        new([1], [2], [new byte[] { 3 }], [4]) { Program = program, Compile = compile, Analyzed = analyzed };

    private sealed class FailingReader(Exception failure) : IUnitFilePieceReader
    {
        public UnitFilePieces Read(string path) => throw failure;
    }
}
