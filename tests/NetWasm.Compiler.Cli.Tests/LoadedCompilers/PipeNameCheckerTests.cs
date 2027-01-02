// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class PipeNameCheckerTests : IPipeFileLocator
{
    private const string Name = "0123456789abcdef0123456789abcdef";

    private string? _folder = "/tmp";

    [Fact]
    public void ALongFolderHasNoRoomForAPipe()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A pipe is no file there.");
        var checker = new PipeNameChecker(this);

        Assert.True(checker.Check(Name));
        _folder = "/" + new string('a', 100);
        Assert.False(checker.Check(Name));
    }

    [Fact]
    public void APipeThatIsNoFileFits()
    {
        _folder = null;

        Assert.True(new PipeNameChecker(this).Check(Name));
        Assert.Throws<ArgumentNullException>("files", () => new PipeNameChecker(null!));
    }

    // The pipe that .NET makes has the file that is looked for, and that a name is checked with.
    [Fact]
    public void FindsTheFileOfAPipe()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A pipe is no file there.");
        var (files, name) = (new PipeFileLocator(), Guid.NewGuid().ToString("N"));

        Assert.False(File.Exists(files.Locate(name)));
        using (new UserPipeCreator(files).Create(name, first: true)) Assert.True(File.Exists(files.Locate(name)));
        Assert.Throws<ArgumentNullException>("files", () => new UserPipeCreator(null!));
        Assert.Throws<ArgumentException>("name", () => files.Locate(""));
    }

    string? IPipeFileLocator.Locate(string name) => _folder is null ? null : $"{_folder}/{name}";
}
