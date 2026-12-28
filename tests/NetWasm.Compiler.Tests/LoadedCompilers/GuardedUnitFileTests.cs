// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

// Each file a served edit keeps, and what happens when the project is not the loaded compiler's any more.
public sealed class GuardedUnitFileTests : IDisposable
{
    private static readonly UnitKeptCompile Kept = new([1], [2], [], [3]);
    private readonly string _folder = Directory.CreateTempSubdirectory("guarded-").FullName;
    private readonly Guard _guard = new();

    public static TheoryData<string> Writes => ["delete", "write", "restamp", "inputs", "kept"];

    [Theory]
    [MemberData(nameof(Writes))]
    public void IsWrittenOnlyWhileTheProjectIsItsOwn(string write)
    {
        using var services = new ServiceCollection().AddServedEdits(_guard).AddNetWasmCompiler().BuildServiceProvider();
        var path = Path.Combine(_folder, "file");
        File.WriteAllText(path, "before");
        Action act = write switch
        {
            "delete" => () => services.GetRequiredService<IUnitFileDeleter>().Delete(path),
            "write" => () => services.GetRequiredService<IUnitFileWriter>().Write(path, static stream => stream.WriteByte(1)),
            "restamp" => () => Assert.True(services.GetRequiredService<IUnitFileRestamper>().Restamp(Path.Combine(_folder, "stamped"), Guid.Empty, Guid.NewGuid())),
            "inputs" => () => services.GetRequiredService<IUnitInputsCommitter>().Commit(_folder, new([1], Guid.Empty), "report"),
            _ => () => services.GetRequiredService<IUnitKeptCompileCommitter>().Commit(_folder, Kept),
        };
        File.WriteAllBytes(Path.Combine(_folder, "stamped"), Guid.Empty.ToByteArray());
        Directory.CreateDirectory(UnitStoreFiles.Directory(_folder));
        var before = Files();

        _guard.Gone = true;
        Assert.Throws<InvalidOperationException>(act);
        Assert.Equal(before, Files());

        _guard.Gone = false;
        act();
        Assert.NotEqual(before, Files());
    }

    // The folder went between the look at the project and the writes.
    [Fact]
    public void AFolderThatIsGoneStaysGone()
    {
        using var services = new ServiceCollection().AddServedEdits(_guard).AddNetWasmCompiler().BuildServiceProvider();
        var gone = Path.Combine(_folder, "gone");

        Assert.Throws<DirectoryNotFoundException>(() => services.GetRequiredService<IUnitInputsCommitter>().Commit(gone, new([1], Guid.Empty), "report"));
        Assert.Throws<DirectoryNotFoundException>(() => services.GetRequiredService<IUnitKeptCompileCommitter>().Commit(gone, Kept));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_folder));
    }

    [Fact]
    public void AFullCompileIsRefused()
    {
        using var services = new ServiceCollection().AddServedEdits(_guard).AddNetWasmCompiler().BuildServiceProvider();

        Assert.IsType<RefusingFullCompileAdmitter>(services.GetRequiredService<IFullCompileAdmitter>());
        Assert.Throws<ArgumentNullException>("services", () => ServedEditServiceCollectionExtensions.AddServedEdits(null!, _guard));
        Assert.Throws<ArgumentNullException>("guard", () => new ServiceCollection().AddServedEdits(null!));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (deleter, writer) = (new UnitFileDeleter(), new UnitFileWriter());
        var stamps = new UnitFileRestamper();
        var inputs = new FileUnitInputsCommitter(writer, new UnitFolderCreator());
        var kept = new FileUnitKeptCompileCommitter(new FileUnitKeptCompileInvalidator(deleter), writer, stamps, new FileUnitKeptPlanLoader(new UnitFilePieceReader(1)), deleter, new UnitFolderCreator());
        Assert.Throws<ArgumentNullException>("files", () => new GuardedUnitFileDeleter(null!, _guard));
        Assert.Throws<ArgumentNullException>("guard", () => new GuardedUnitFileDeleter(deleter, null!));
        Assert.Throws<ArgumentNullException>("files", () => new GuardedUnitFileWriter(null!, _guard));
        Assert.Throws<ArgumentNullException>("guard", () => new GuardedUnitFileWriter(writer, null!));
        Assert.Throws<ArgumentNullException>("files", () => new GuardedUnitFileRestamper(null!, _guard));
        Assert.Throws<ArgumentNullException>("guard", () => new GuardedUnitFileRestamper(stamps, null!));
        Assert.Throws<ArgumentNullException>("files", () => new GuardedUnitInputsCommitter(null!, _guard));
        Assert.Throws<ArgumentNullException>("guard", () => new GuardedUnitInputsCommitter(inputs, null!));
        Assert.Throws<ArgumentNullException>("files", () => new GuardedUnitKeptCompileCommitter(null!, _guard));
        Assert.Throws<ArgumentNullException>("guard", () => new GuardedUnitKeptCompileCommitter(kept, null!));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string[] Files() => [.. Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
        .Select(static path => $"{path} {Convert.ToHexString(File.ReadAllBytes(path))}")];

    private sealed class Guard : IProjectFilesGuard
    {
        public bool Gone { get; set; }

        public void Check()
        {
            if (Gone) throw new InvalidOperationException("gone");
        }
    }
}
