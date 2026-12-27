// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class GuardedArtifactTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "guarded-" + Guid.NewGuid().ToString("N"));
    private readonly Guard _guard = new();

    [Theory]
    [InlineData("text")]
    [InlineData("bytes")]
    [InlineData("delete")]
    public void AnOutputIsWrittenOnlyWhileTheProjectIsItsOwn(string write)
    {
        using var services = new ServiceCollection().AddGuardedArtifacts(_guard).BuildServiceProvider();
        File.WriteAllText(_path, "before");
        Action act = write switch
        {
            "text" => () => services.GetRequiredService<ITextFileWriter>().Write(_path, "after"),
            "bytes" => () => services.GetRequiredService<IBinaryFileWriter>().Write(_path, [1]),
            _ => () => services.GetRequiredService<IFileDeleter>().Delete(_path),
        };

        _guard.Gone = true;
        Assert.Throws<LoadedCompilerReplacedException>(act);
        Assert.Equal("before", File.ReadAllText(_path));

        _guard.Gone = false;
        act();
        Assert.False(File.Exists(_path) && File.ReadAllText(_path) == "before");
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("services", () => GuardedArtifactServiceCollectionExtensions.AddGuardedArtifacts(null!, _guard));
        Assert.Throws<ArgumentNullException>("guard", () => new ServiceCollection().AddGuardedArtifacts(null!));
        Assert.Throws<ArgumentNullException>("files", () => new GuardedTextFileWriter(null!, _guard));
        Assert.Throws<ArgumentNullException>("guard", () => new GuardedTextFileWriter(new SystemTextFileWriter(), null!));
        Assert.Throws<ArgumentNullException>("files", () => new GuardedBinaryFileWriter(null!, _guard));
        Assert.Throws<ArgumentNullException>("guard", () => new GuardedBinaryFileWriter(new SystemBinaryFileWriter(), null!));
        Assert.Throws<ArgumentNullException>("files", () => new GuardedFileDeleter(null!, _guard));
        Assert.Throws<ArgumentNullException>("guard", () => new GuardedFileDeleter(new SystemFileDeleter(), null!));
    }

    public void Dispose() => File.Delete(_path);

    private sealed class Guard : IProjectFilesGuard
    {
        public bool Gone { get; set; }

        public void Check()
        {
            if (Gone) throw new LoadedCompilerReplacedException();
        }
    }
}
