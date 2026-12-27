// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ProgramCopies;

namespace NetWasm.Compiler.Tests.ProgramCopies;

public sealed class UserFolderMakerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("netwasm-user-folder-").FullName;
    private readonly Folders _folders = new();

    private string Wanted => Path.Combine(_root, "NetWasm", "nwc", "one");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void MakesOneThatIsClosedToOthers()
    {
        Assert.True(Make());
        Assert.True(Make());

        Assert.True(Directory.Exists(Wanted));
        // The folders above it hold other files too.
        Assert.Equal([Wanted], _folders.Created);
    }

    [Fact]
    public void OneThatIsOpenToOthersIsNotUsed()
    {
        _folders.Closed = false;

        Assert.False(Make());
    }

    [Fact]
    public void WithoutAFolderOfTheUserThereIsNone()
    {
        Assert.False(new UserFolderMaker("", _folders, _folders, _folders).Make(Wanted));
        Assert.Empty(_folders.Created);
    }

    [Fact]
    public void OnANetworkThereIsNone()
    {
        _folders.Local = false;

        Assert.False(Make());
        Assert.Empty(Directory.GetFileSystemEntries(_root));
    }

    [Theory]
    [InlineData("NetWasm")]
    [InlineData("NetWasm/nwc")]
    [InlineData("NetWasm/nwc/one")]
    public void ALinkIsNotUsed(string name)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() && !Environment.IsPrivilegedProcess, "Only an administrator can make one there.");
        var elsewhere = Directory.CreateDirectory(Path.Combine(_root, "elsewhere")).FullName;
        var link = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        Directory.CreateSymbolicLink(link, elsewhere);

        Assert.False(Make());
        Assert.Empty(Directory.GetFileSystemEntries(elsewhere));
    }

    [Fact]
    public void AFileInItsPlaceIsNoFolder()
    {
        File.WriteAllText(Path.Combine(_root, "NetWasm"), "");

        Assert.False(Make());
    }

    // NotSupportedException: a disk without access lists. InvalidOperationException: an error that only Windows has a number for.
    [Theory]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(NotSupportedException))]
    [InlineData(typeof(InvalidOperationException))]
    public void OneThatCannotBeMadeOrCheckedIsNone(Type error)
    {
        _folders.CreateFails = (Exception)Activator.CreateInstance(error)!;
        Assert.False(Make());

        (_folders.CreateFails, _folders.CheckFails) = (null, _folders.CreateFails);
        Assert.False(Make());
    }

    [Theory]
    [InlineData("..")]
    [InlineData("../other")]
    [InlineData(".")]
    public void OneOutsideTheUsersFolderIsRefused(string name)
    {
        Assert.False(new UserFolderMaker(_root, _folders, _folders, _folders).Make(Path.Combine(_root, name)));
        Assert.Empty(_folders.Created);
    }

    [Fact]
    public void KnowsADiskOfThisMachine()
    {
        var disks = new LocalFolderChecker();

        Assert.False(disks.Check(OperatingSystem.IsWindows() ? @"\\server\share\folder" : "/proc"));
        Assert.Throws<ArgumentException>("folder", () => disks.Check(""));
        if (OperatingSystem.IsWindows()) Assert.True(disks.Check(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)));
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        Assert.Throws<ArgumentNullException>("userFolder", () => new UserFolderMaker(null!, _folders, _folders, _folders));
        Assert.Throws<ArgumentNullException>("disks", () => new UserFolderMaker(_root, null!, _folders, _folders));
        Assert.Throws<ArgumentNullException>("folders", () => new UserFolderMaker(_root, _folders, null!, _folders));
        Assert.Throws<ArgumentNullException>("closed", () => new UserFolderMaker(_root, _folders, _folders, null!));
        Assert.Throws<ArgumentException>("folder", () => new UserFolderMaker(_root, _folders, _folders, _folders).Make(""));
    }

    private bool Make() => new UserFolderMaker(_root, _folders, _folders, _folders).Make(Wanted);

    private sealed class Folders : IClosedFolderCreator, IClosedFolderChecker, ILocalFolderChecker
    {
        public List<string> Created { get; } = [];

        public bool Local { get; set; } = true;

        public bool Closed { get; set; } = true;

        public Exception? CreateFails { get; set; }

        public Exception? CheckFails { get; set; }

        public bool Check(string folder) => Local;

        public void Create(DirectoryInfo folder)
        {
            if (CreateFails is not null) throw CreateFails;
            Created.Add(folder.FullName);
            folder.Create();
        }

        public bool Check(DirectoryInfo folder) => CheckFails is null ? Closed : throw CheckFails;
    }
}
