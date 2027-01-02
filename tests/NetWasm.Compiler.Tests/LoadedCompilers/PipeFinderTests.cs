// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO.Pipes;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class PipeFinderTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("netwasm-pipes-").FullName;

    // With files in place of pipes: only a name that nobody has says that none is there.
    [Theory]
    [InlineData("none", false)]
    [InlineData("connects", true)]
    [InlineData("refuses", true)]
    [InlineData("busy", true)]
    public void EveryAnswerButNoneIsAPipe(string name, bool isThere)
    {
        var path = Path.Combine(_folder, name);
        if (name == "refuses") Directory.CreateDirectory(path);
        else if (isThere) File.WriteAllText(path, "");
        using var busy = name == "busy" ? new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None) : null;

        Assert.Equal(isThere, new WindowsPipeFinder(_folder + Path.DirectorySeparatorChar).IsThere(name));
    }

    [Fact]
    public void FindsAPipeOfWindows()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Elsewhere a pipe is no file of that folder.");
        var name = Guid.NewGuid().ToString("N");
        var finder = new WindowsPipeFinder(WindowsPipeFinder.Folder);
        Assert.False(finder.IsThere(name));
        using (new NamedPipeServerStream(name, PipeDirection.InOut, 1))
        {
            Assert.True(finder.IsThere(name));
            // Now somebody is connected to the only one.
            using var client = new NamedPipeClientStream(name);
            Assert.True(finder.IsThere(name));
        }

        Assert.False(finder.IsThere(name));
    }

    [Fact]
    public void ElsewhereAPipeTellsNothing() => Assert.False(new NoPipeFinder().IsThere("any"));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("folder", () => new WindowsPipeFinder(null!));
        Assert.Throws<ArgumentException>("name", () => new WindowsPipeFinder(_folder).IsThere(""));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
