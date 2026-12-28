// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using NetWasm.Compiler.ProgramCopies;

namespace NetWasm.Compiler.Tests.ProgramCopies;

[SupportedOSPlatform("windows")]
public sealed class WindowsClosedFolderTests : IDisposable
{
    private readonly DirectoryInfo _root;
    private readonly WindowsClosedFolderCreator _folders = new(new WindowsFolderUserReader());
    private readonly WindowsClosedFolderChecker _closed = new(new WindowsFolderUserReader());

    public WindowsClosedFolderTests()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows has such lists.");
        _root = Directory.CreateTempSubdirectory("netwasm-access-");
    }

    private DirectoryInfo Folder => new(Path.Combine(_root.FullName, "one"));

    public void Dispose() => _root?.Delete(recursive: true);

    [Fact]
    public void ANewFolderIsForTheUserTheSystemAndAdministratorsOnly()
    {
        _folders.Create(Folder);

        Assert.True(_closed.Check(Folder));
        var list = Folder.GetAccessControl();
        using var user = WindowsIdentity.GetCurrent();
        Assert.True(list.AreAccessRulesProtected);
        Assert.Equal(new[] { user.User!.Value, "S-1-5-18", "S-1-5-32-544" }.Order(StringComparer.Ordinal),
            list.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().Select(static rule => rule.IdentityReference.Value).Order(StringComparer.Ordinal));

        // What is made in it takes over that list, and can be used.
        File.WriteAllText(Path.Combine(Folder.FullName, "file"), "text");
        Assert.Equal(3, new FileInfo(Path.Combine(Folder.FullName, "file")).GetAccessControl().GetAccessRules(true, true, typeof(SecurityIdentifier)).Count);
    }

    [Fact]
    public void AFolderThatTakesOverTheListAboveIsNotClosed()
    {
        Folder.Create();

        Assert.False(_closed.Check(Folder));
    }

    [Fact]
    public void AFolderThatEverybodyMayReadIsNotClosed()
    {
        _folders.Create(Folder);
        var list = Folder.GetAccessControl();
        list.AddAccessRule(new(new SecurityIdentifier(WellKnownSidType.WorldSid, null), FileSystemRights.Read, AccessControlType.Allow));
        Folder.SetAccessControl(list);

        Assert.False(_closed.Check(Folder));
    }

    [Fact]
    public void ARuleThatTakesRightsAwayLeavesAFolderClosed()
    {
        _folders.Create(Folder);
        var list = Folder.GetAccessControl();
        list.AddAccessRule(new(new SecurityIdentifier(WellKnownSidType.WorldSid, null), FileSystemRights.TakeOwnership, AccessControlType.Deny));
        Folder.SetAccessControl(list);

        Assert.True(_closed.Check(Folder));
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        Assert.Throws<ArgumentNullException>("folder", () => _folders.Create(null!));
        Assert.Throws<ArgumentNullException>("folder", () => _closed.Check(null!));
        Assert.Throws<ArgumentNullException>("users", () => new WindowsClosedFolderCreator(null!));
        Assert.Throws<ArgumentNullException>("users", () => new WindowsClosedFolderChecker(null!));
    }
}
