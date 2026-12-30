// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.Build.Evaluation;
using NetWasm.FastEdits.Projects;

namespace NetWasm.FastEdits.Tests.Projects;

public sealed class ConditionFileFinderTests : IDisposable
{
    private readonly TestFolder _folder = new();

    static ConditionFileFinderTests() => MSBuildFolder.Use();

    public void Dispose() => _folder.Dispose();

    private string At(string path) => Path.GetFullPath(Path.Combine(_folder.Root, "app", path));

    private ConditionFiles Find(string content)
    {
        using var collection = new ProjectCollection();
        return new ConditionFileFinder().Find(new(_folder.Write("app/App.csproj", $"<Project>{content}</Project>"), null, null, collection));
    }

    [Theory]
    [InlineData("<PropertyGroup><X Condition=\"Exists('one.cs')\">1</X></PropertyGroup>", "one.cs")]
    [InlineData("<PropertyGroup Condition=\"!exists ( 'sub\\one.cs' ) And Exists('App.csproj')\" />", "sub/one.cs")]
    [InlineData("<PropertyGroup><N>two</N></PropertyGroup><Choose><When Condition=\"Exists('$(N)')\" /></Choose>", "two")]
    [InlineData("<ItemGroup><Compile Include=\"a.cs\" Condition=\"Exists('$(None)') Or Exists('../b.cs')\" /></ItemGroup>", "../b.cs")]
    [InlineData("<PropertyGroup Condition=\"Exists('$([System.IO.Path]::Combine(`sub`, `b.cs`))')\" />", "sub/b.cs")]
    [InlineData("<Import Project=\"one.props\" Condition=\"Exists('one.props')\" />", "one.props")]
    public void FindsWhatIsNotThere(string content, string expected) => Assert.Equal([At(expected)], Find(content).Awaited);

    [Fact]
    public void LooksIntoWhatIsImported()
    {
        _folder.Write("app/one.props", """<Project><PropertyGroup Condition="Exists('b.cs')" /></Project>""");

        Assert.Equal([At("a.cs"), At("b.cs")], Find("""<Import Project="one.props" /><PropertyGroup Condition="Exists('a.cs')" />""").Awaited);
    }

    // It runs in each build, and never in an evaluation.
    [Theory]
    [InlineData("")]
    [InlineData("<Target Name=\"T\" Condition=\"Exists('a.cs')\"><PropertyGroup Condition=\"Exists(b)\" /></Target>")]
    public void ATargetAwaitsNothing(string content) => Assert.Equal([], Find(content).Awaited);

    [Theory]
    [InlineData("<PropertyGroup><X>$([System.IO.File]::Exists('a.cs'))</X></PropertyGroup>")]
    [InlineData("<ItemGroup><A Include=\"$([System.IO.Directory]::GetFiles('.', '*.cs'))\" /></ItemGroup>")]
    [InlineData("<PropertyGroup Condition=\"Exists(b)\" />")]
    public void WhatNobodyCanFollowIsUnknown(string content)
    {
        var files = Find(content + "<PropertyGroup Condition=\"Exists('b.cs')\" />");

        Assert.False(files.AreAll);
        Assert.Equal([At("b.cs")], files.Awaited);
    }

    // Those files read what is theirs. What they look for counts all the same.
    [Fact]
    public void TheSdkMayReadFiles()
    {
        _folder.Write("sdk/sdk.props", """<Project><PropertyGroup Condition="Exists(b) Or Exists('b.cs')"><X>$([System.IO.File]::Exists('a'))</X></PropertyGroup></Project>""");

        var files = Find("""<PropertyGroup><NetCoreRoot>$(MSBuildProjectDirectory)/../sdk/</NetCoreRoot></PropertyGroup><Import Project="../sdk/sdk.props" />""");

        Assert.True(files.AreAll);
        Assert.Equal([At("b.cs")], files.Awaited);
    }

    // A build notes the project's other files.
    [Fact]
    public void FindsTheCSharpFilesAndFoldersThatAreThere()
    {
        _folder.Write("app/sub/one.CS", "");
        _folder.Write("app/sub.cs/one.txt", "");

        Assert.Equal([At("sub"), At("sub.cs"), At("sub/one.CS")], Find("""<PropertyGroup Condition="Exists('sub') Or Exists('sub/one.CS') Or Exists('App.csproj') Or Exists('sub.cs') Or Exists('two.cs')" />""").Found);
    }

    [Fact]
    public void NeedsAProject() => Assert.Throws<ArgumentNullException>("project", () => new ConditionFileFinder().Find(null!));
}
