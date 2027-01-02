// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Tasks.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

public sealed class EditArgumentsWriterTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("netwasm-edit-arguments-").FullName;
    private readonly string _path;

    public EditArgumentsWriterTests() => _path = Path.Combine(_folder, "nwc.rsp");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void ReplacesWhatIsThere()
    {
        File.WriteAllText(_path, "longer than the new ones");
        // Of a build that was stopped.
        File.WriteAllText(_path + ".new", "longer than the new ones");

        Assert.Null(EditArgumentsWriter.Write(_path, "-nologo"));

        Assert.Equal("-nologo", File.ReadAllText(_path));
        Assert.Equal([_path], Directory.GetFiles(_folder));
    }

    // An edit must not take those of an earlier build.
    [Fact]
    public void AFailureLeavesNone()
    {
        File.WriteAllText(_path, "of an earlier build");
        Directory.CreateDirectory(_path + ".new");

        Assert.Contains(_path + ".new", EditArgumentsWriter.Write(_path, "-nologo"), StringComparison.Ordinal);

        Assert.False(File.Exists(_path));
    }

    [Fact]
    public void SaysThatTheFolderIsGone() => Assert.NotNull(EditArgumentsWriter.Write(Path.Combine(_folder, "gone", "nwc.rsp"), "-nologo"));
}
