// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Evaluation;
using NetWasm.FastEdits.Projects;

namespace NetWasm.FastEdits.Tests.Projects;

public sealed class ProjectViewerTests : IDisposable, ITargetChecker
{
    private readonly TestFolder _folder = new();
    private string? _obstacle;

    // Without it the library looks for the program that runs it.
    static ProjectViewerTests() => MSBuildFolder.Use();

    public void Dispose() => _folder.Dispose();

    string? ITargetChecker.Find(Project project) => _obstacle;

    private string At(string path) => Path.GetFullPath(Path.Combine(_folder.Root, "app", path));

    private ProjectView View(string content, params (string Name, string Value)[] properties) =>
        new ProjectViewer(this).View(_folder.Write("app/App.csproj", $"<Project>{content}</Project>"), properties.ToDictionary(static property => property.Name, static property => property.Value));

    [Fact]
    public void HasEachImportedFile()
    {
        _folder.Write("app/one.props", """<Project><Import Project="two.props" Condition="'$(Two)' == 'true'" /></Project>""");
        _folder.Write("app/two.props", "<Project />");
        const string Import = """<Import Project="one.props" />""";

        Assert.Equal([At("App.csproj"), At("one.props"), At("two.props")], View(Import, ("Two", "true")).Files);
        // It evaluates with the properties of the build, and never with what it has read before.
        Assert.Equal([At("App.csproj"), At("one.props")], View(Import).Files);
        _folder.Write("app/one.props", "<Project />");
        Assert.Equal([At("App.csproj"), At("one.props")], View(Import, ("Two", "true")).Files);
    }

    [Fact]
    public void HasTheFoldersOfEachWildcardThatTakesACSharpFile()
    {
        _folder.Write("app/sub/a.cs", "");
        _folder.Write("linked/b.cs", "");

        var view = View("""
            <ItemGroup>
              <Compile Include="sub/a.cs;../linked/b.cs" />
              <!-- Nothing is there yet. One kind of item may be made of another. -->
              <Shared Include="..\empty\**\*.cs" Exclude="../empty/obj/**" />
              <Any Include="../any/part*/*" />
              <Compile Include="sub/deep/**/?.cs" />
              <Text Include="../text/**/*.resx;../text/one.txt" />
            </ItemGroup>
            """);

        Assert.Equal(new[] { At("."), At("../any"), At("../empty"), At("../linked") }.Select(Path.TrimEndingDirectorySeparator).Order(StringComparer.Ordinal), view.Folders);
        Assert.Equal([At("sub/a.cs"), At("../linked/b.cs")], view.Compiled);
    }

    // It is no folder of a file that only begins with the same letters.
    [Fact]
    public void AFolderBesideTheProjectIsNotInIt() =>
        Assert.Equal([At("."), At("../app2")], View("""<ItemGroup><Compile Include="../app2/a.cs" /></ItemGroup>""").Folders.Select(static folder => folder));

    [Fact]
    public void SaysWhatATargetDoes()
    {
        Assert.Null(View("").Obstacle);
        _obstacle = "It does";

        Assert.Equal("It does", View("").Obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("targets", () => new ProjectViewer(null!));
        Assert.Throws<ArgumentException>("project", () => new ProjectViewer(this).View("", new Dictionary<string, string>()));
        Assert.Throws<ArgumentNullException>("properties", () => new ProjectViewer(this).View("App.csproj", null!));
    }
}
