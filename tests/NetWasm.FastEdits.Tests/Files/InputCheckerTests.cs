// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Tests.Files;

public sealed class InputCheckerTests : IDisposable
{
    private readonly TestFolder _folder = new();
    private readonly InputChecker _checker = new(new FileStateReader());
    private readonly string _file;
    private readonly Dictionary<string, FileState> _inputs;

    public InputCheckerTests()
    {
        _file = _folder.Write("App.csproj", "one");
        File.SetLastWriteTimeUtc(_file, new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc));
        _inputs = new() { [_file] = new(3, new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc)) };
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void TakesFilesThatAreAsTheyWere() => _checker.Check(_inputs);

    [Fact]
    public void NeedsABuildForAnotherTime()
    {
        File.SetLastWriteTimeUtc(_file, new(2026, 1, 2, 3, 4, 6, DateTimeKind.Utc));

        Assert.Equal($"{_file} changed.", Assert.Throws<BuildNeededException>(() => _checker.Check(_inputs)).Message);
    }

    [Fact]
    public void NeedsABuildForAnotherSize()
    {
        File.WriteAllText(_file, "longer");
        File.SetLastWriteTimeUtc(_file, _inputs[_file].Written);

        Assert.Equal($"{_file} changed.", Assert.Throws<BuildNeededException>(() => _checker.Check(_inputs)).Message);
    }

    [Fact]
    public void NeedsABuildForADeletedFile()
    {
        File.Delete(_file);

        Assert.Equal($"{_file} is gone.", Assert.Throws<BuildNeededException>(() => _checker.Check(_inputs)).Message);
    }

    [Fact]
    public void NeedsABuildForWhatIsThereNow()
    {
        var (file, folder) = (Path.Combine(_folder.Root, "sub", "one"), Path.Combine(_folder.Root, "sub"));
        _inputs[file] = FileState.Missing;
        _checker.Check(_inputs);
        _folder.Write("sub/one", "");

        Assert.Equal($"{file} is there now.", Assert.Throws<BuildNeededException>(() => _checker.Check(_inputs)).Message);
        File.Delete(file);
        _checker.Check(_inputs);
        // A condition of a project may wait for a folder.
        _inputs[folder] = FileState.Missing;
        Assert.Equal($"{folder} is there now.", Assert.Throws<BuildNeededException>(() => _checker.Check(_inputs)).Message);
    }

    // The time of a link is not that of the file behind it.
    [Fact]
    public void LooksAtTheFileBehindALink()
    {
        var link = Path.Combine(_folder.Root, "link");
        File.CreateSymbolicLink(Path.Combine(_folder.Root, "between"), _file);
        File.CreateSymbolicLink(link, Path.Combine(_folder.Root, "between"));
        var files = new FileStateReader();
        var before = files.Read(link);

        File.WriteAllText(_file, "longer");

        Assert.Equal(_inputs[_file], before);
        Assert.Equal(files.Read(_file), files.Read(link));
        File.Delete(_file);
        Assert.Null(files.Read(link));
    }

    [Fact]
    public void AFolderIsNoFile() => Assert.Null(new FileStateReader().Read(_folder.Root));
}
