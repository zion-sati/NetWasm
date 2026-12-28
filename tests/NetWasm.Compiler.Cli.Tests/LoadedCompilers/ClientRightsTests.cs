// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO.Pipes;
using System.Runtime.Versioning;
using System.Security.Principal;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class ClientRightsTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void OnlyTheSameRightsDo(bool own, bool client, bool same) =>
        Assert.Equal(same, new WindowsClientRightsChecker(new Rights(new("user", own)), new Rights(new("user", client))).Check(Stream.Null));

    [Fact]
    public void AnotherUserOrOneWhomWindowsDoesNotNameDoesNot()
    {
        var own = new Rights(new("user", false));
        Assert.False(new WindowsClientRightsChecker(own, new Rights(new("another", false))).Check(Stream.Null));
        Assert.False(new WindowsClientRightsChecker(own, new Rights(null)).Check(Stream.Null));
        Assert.Throws<ArgumentNullException>("users", () => new WindowsClientRightsChecker(null!, own));
        Assert.Throws<ArgumentNullException>("clients", () => new WindowsClientRightsChecker(own, null!));
    }

    [Fact]
    public void ReadsItsOwnRightsFirst()
    {
        var read = new List<string>();
        var rights = new Rights(new("user", false), read);

        Assert.True(new WindowsClientRightsChecker(rights, rights).Check(Stream.Null));

        Assert.Equal(["own", "client"], read);
    }

    // Another user cannot open the pipe there.
    [Fact]
    public void ElsewhereThePipeDecides() => Assert.True(new SameUserRightsChecker().Check(Stream.Null));

    [Fact]
    public async Task WindowsNamesAClientThatHasSaidSomething()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Elsewhere the pipe decides.");
        // For the analyzer.
        if (!OperatingSystem.IsWindows()) return;
        var own = new WindowsUserRightsReader().Read();

        Assert.Equal(own, await Named(TokenImpersonationLevel.None, new WindowsUserRightsReader()));
        Assert.Equal(own, await Named(TokenImpersonationLevel.Identification, new WindowsUserRightsReader()));
        // It hides who it is: Windows refuses to say, or names nobody's account.
        Assert.NotEqual(own, await Named(TokenImpersonationLevel.Anonymous, new WindowsUserRightsReader()));
        Assert.Throws<ArgumentNullException>("users", NoUsers);
        Assert.Throws<ArgumentNullException>("client", NoClient);
    }

    [SupportedOSPlatform("windows")]
    private static async Task<WindowsUserRights?> Named(TokenImpersonationLevel level, IWindowsUserRightsReader users)
    {
        var name = Guid.NewGuid().ToString("N");
        using var listener = new PipeListener(name, new UserPipeCreator(new PipeFileLocator()));
        await using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.CurrentUserOnly, level);
        await client.ConnectAsync(TestContext.Current.CancellationToken);
        await using var served = listener.Accept(TimeSpan.FromSeconds(30))!;
        // A write waits until somebody reads it.
        var said = Task.Run(() => client.WriteByte(1), TestContext.Current.CancellationToken);
        Assert.Equal(1, served.ReadByte());
        await said;
        return new WindowsClientRightsReader(users).Read(served);
    }

    [SupportedOSPlatform("windows")]
    private static object NoUsers() => new WindowsClientRightsReader(null!);

    [SupportedOSPlatform("windows")]
    private static object? NoClient() => new WindowsClientRightsReader(new WindowsUserRightsReader()).Read(null!);

    private sealed class Rights(WindowsUserRights? rights, List<string>? read = null) : IWindowsUserRightsReader, IWindowsClientRightsReader
    {
        public WindowsUserRights Read()
        {
            read?.Add("own");
            return rights!;
        }

        public WindowsUserRights? Read(Stream client)
        {
            read?.Add("client");
            return rights;
        }
    }
}
