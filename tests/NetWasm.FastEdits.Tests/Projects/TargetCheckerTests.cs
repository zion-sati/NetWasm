// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Evaluation;
using NetWasm.FastEdits.Projects;

namespace NetWasm.FastEdits.Tests.Projects;

// Which targets keep a project from having edits without a build, since the build makes something of the C# files with them.
public sealed class TargetCheckerTests : IDisposable
{
    private readonly TestFolder _folder = new();

    static TargetCheckerTests() => MSBuildFolder.Use();

    public void Dispose() => _folder.Dispose();

    private string Folder(string name) => Path.Combine(_folder.Root, name) + Path.DirectorySeparatorChar;

    // A part of what the SDK has, and the user's own.
    private string? Find(string content)
    {
        _folder.Write("dotnet/sdk/Sdk.targets", """
            <Project>
              <PropertyGroup><BuildDependsOn>BeforeBuild;$(UserDependsOn);CoreBuild;AfterBuild</BuildDependsOn></PropertyGroup>
              <Target Name="CoreCompile"><Csc Sources="@(Compile)" /></Target>
              <Target Name="CoreBuild" DependsOnTargets="$(CoreDependsOn)" />
              <Target Name="Build" DependsOnTargets="$(BuildDependsOn)" />
            </Project>
            """);
        _folder.Write("app/a.cs", "");
        var project = _folder.Write("app/App.csproj", $"""
            <Project>
              <PropertyGroup>
                <NetCoreRoot>{Folder("dotnet")}</NetCoreRoot>
                <NuGetPackageRoot>{Folder("packages")}</NuGetPackageRoot>
                <MSBuildProjectExtensionsPath>{Folder("app/obj")}</MSBuildProjectExtensionsPath>
              </PropertyGroup>
              <ItemGroup><Compile Include="a.cs" /></ItemGroup>
              {content}
              <Import Project="{Folder("dotnet/sdk")}Sdk.targets" Condition="!$([System.String]::new('{content.Contains("Override", StringComparison.Ordinal)}').Equals('True'))" />
            </Project>
            """);
        using var projects = new ProjectCollection();
        return new TargetChecker().Find(new(project, null, null, projects));
    }

    private static string Target(string hook, string content) => $"""<Target Name="Own" {hook}>{content}</Target>""";

    [Theory]
    // By its name.
    [InlineData("""<Copy SourceFiles="@(Compile)" DestinationFolder="page" />""")]
    [InlineData("""<Copy SourceFiles="@( compile ->'%(FullPath)')" DestinationFolder="page" />""")]
    [InlineData("""<Copy SourceFiles="%(Compile.FullPath)" DestinationFolder="page" />""")]
    [InlineData("""<Message Text="%( Compile . Identity )" />""")]
    [InlineData("""<Copy SourceFiles="a.cs" DestinationFolder="page" />""")]
    [InlineData("""<ItemGroup><Shown Include="**/*" /></ItemGroup><Copy SourceFiles="@(Shown)" DestinationFolder="page" />""")]
    [InlineData("""<PropertyGroup><Text>$([System.IO.File]::ReadAllText('a.cs'))</Text></PropertyGroup>""")]
    // It may read them, whatever it is told.
    [InlineData("""<Exec Command="make" />""")]
    [InlineData("""<MSBuild Projects="Other.csproj" />""")]
    [InlineData("""<CallTarget Targets="Other" />""")]
    public void ATargetThatUsesCSharpFilesCounts(string content)
    {
        Assert.Contains("The target Own in ", Find(Target("BeforeTargets=\"CoreCompile\"", content)), StringComparison.Ordinal);

        Assert.Null(Find(Target("AfterTargets=\"Build;Publish\"", content)));
    }

    [Theory]
    [InlineData("""<Copy SourceFiles="image.png" DestinationFolder="page" />""")]
    [InlineData("""<ItemGroup><Shown Include="images/**/*.png;App.csproj" /></ItemGroup><Message Text="@(Shown)" /><Error Condition="'$(Never)' == 'true'" />""")]
    [InlineData("""<Copy SourceFiles="App.csproj" DestinationFolder="page" />""")]
    [InlineData("""<ItemGroup><Shown Include="App.csproj" /></ItemGroup><Message Text="@(Shown->'%(Compile)')" />""")]
    [InlineData("")]
    public void OneThatDoesNotIsLeft(string content) => Assert.Null(Find(Target("BeforeTargets=\"CoreCompile\"", content)));

    // Each of these makes the target run before the step of nwc.
    [Theory]
    [InlineData("BeforeTargets=\"Build\" AfterTargets=\"CoreCompile\"", "", true)]
    [InlineData("AfterTargets=\" CoreCompile ; Build\"", "", true)]
    [InlineData("", "<PropertyGroup><UserDependsOn>Other;own</UserDependsOn></PropertyGroup>", true)]
    [InlineData("", """<Target Name="Second" DependsOnTargets="$(Names)" /><PropertyGroup><Names>Own</Names></PropertyGroup>""", true)]
    [InlineData("AfterTargets=\"Publish\"", "", false)]
    // What names it runs before what it hooks into.
    [InlineData("AfterTargets=\"Publish\"", "<PropertyGroup><BuildDependsOn>Own;CoreBuild</BuildDependsOn></PropertyGroup>", true)]
    [InlineData("BeforeTargets=\"AfterBuild\"", """<Target Name="Second" DependsOnTargets="Own" />""", true)]
    // Nothing runs it.
    [InlineData("", "", false)]
    [InlineData("", "<PropertyGroup><Unrelated>Own</Unrelated></PropertyGroup>", false)]
    public void ItCountsOnlyIfItRunsInTime(string hook, string more, bool counts) => Assert.Equal(counts, Find(Target(hook, """<Exec Command="make" />""") + more) is not null);

    [Fact]
    public void AnInitialTargetRuns()
    {
        _folder.Write("app/own.targets", $"""<Project InitialTargets="Own">{Target("", """<Exec Command="make" />""")}</Project>""");

        Assert.Equal($"The target Own in {Path.Combine(_folder.Root, "app", "own.targets")} runs Exec.", Find("""<Import Project="own.targets" />"""));
    }

    [Fact]
    public void AnEscapedNameIsTheSame() =>
        Assert.Contains("The target Own;Too in ", Find("""<Target Name="Own%3bToo" BeforeTargets="CoreCompile"><Exec Command="make" /></Target>"""), StringComparison.Ordinal);

    // The SDK runs it by this name, whatever it hooks into besides.
    [Theory]
    [InlineData("BeforeBuild", "", true)]
    [InlineData("BeforeBuild", "AfterTargets=\"Publish\"", true)]
    [InlineData("AfterBuild", "", false)]
    [InlineData("AfterBuild", "AfterTargets=\"Publish\"", false)]
    public void AWellKnownTargetHasItsTime(string name, string hook, bool counts) => Assert.Equal(counts, Find($"""<Target Name="{name}" {hook}><Exec Command="make" /></Target>""") is not null);

    [Theory]
    [InlineData("""<ItemGroup><Mine Include="@(Compile)" /></ItemGroup>""", "@(Mine)")]
    [InlineData("""<CreateItem Include="@(Compile)"><Output TaskParameter="Include" ItemName="Mine" /></CreateItem>""", "@(Mine)")]
    [InlineData("""<PropertyGroup><Mine>@(Compile)</Mine></PropertyGroup>""", "$(Mine)")]
    [InlineData("""<CreateProperty Value="@(Compile)"><Output TaskParameter="Value" PropertyName="Mine" /></CreateProperty>""", "$(Mine)")]
    public void WhatOneTargetMakesOfThemCountsInAnother(string makes, string uses)
    {
        // The first alone does nothing with them that lasts, and runs too late.
        var first = $"""<Target Name="First" AfterTargets="Publish">{makes}</Target>""";
        var second = $"""<Target Name="Second" AfterTargets="Publish"><ItemGroup><Next Include="{uses}" /></ItemGroup></Target>""";

        var third = Target("BeforeTargets=\"CoreCompile\"", """<WriteLinesToFile File="page/list.txt" Lines="@(Next)" />""");

        Assert.Contains("The target Own", Find(first + second + third), StringComparison.Ordinal);
        Assert.Contains("The target Own", Find(third + second + first), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""<ItemGroup><Mine Include="a.cs" /></ItemGroup>""", "@(Mine)")]
    [InlineData("<PropertyGroup><Mine>x/a.cs</Mine></PropertyGroup>", "$(Mine)")]
    [InlineData("""<ItemGroup><My-Own Include="a.cs" /></ItemGroup>""", "@(My-Own->'%(FullPath)')")]
    [InlineData("<PropertyGroup><My-Own>x/a.cs</My-Own></PropertyGroup>", "$(My-Own)")]
    public void AnItemOrAPropertyOfTheProjectCanNameOne(string named, string uses) =>
        Assert.NotNull(Find(named + Target("BeforeTargets=\"CoreCompile\"", $"""<Copy SourceFiles="{uses}" DestinationFolder="page" />""")));

    [Theory]
    [InlineData("packages/some.package/1.0.0/build/some.targets", "@(Compile)", true)]
    // It knows what it runs, and nearly every package runs something.
    [InlineData("packages/some.package/1.0.0/build/some.targets", "@(None)", false)]
    [InlineData("packages/netwasm.sdk/1.0.0/build/some.targets", "@(Compile)", false)]
    [InlineData("packages/Avalonia/12.0.0/build/some.targets", "@(Compile)", false)]
    [InlineData("packages/some.package/1.0.0/build/some.targets", "@(IntermediateAssembly->'%(FullPath)')", true)]
    [InlineData("packages/netwasm.sdk/1.0.0/build/some.targets", "@(IntermediateAssembly)", false)]
    [InlineData("packages/avalonia/12.0.0/build/some.targets", "@(IntermediateAssembly)", false)]
    [InlineData("packages/microsoft.dotnet.ilcompiler/11.0.1/build/some.targets", "@(IntermediateAssembly)", false)]
    [InlineData("dotnet/packs/some.targets", "@(Compile)", false)]
    [InlineData("app/obj/App.nuget.g.targets", "@(Compile)", false)]
    [InlineData("shared/some.targets", "@(None)", true)]
    public void AFilesPlaceSaysWhoseItIs(string file, string uses, bool counts)
    {
        _folder.Write(file, $"<Project>{Target("BeforeTargets=\"CoreCompile\"", $"""<Exec Command="make {uses}" />""")}</Project>");

        Assert.Equal(counts, Find($"""<Import Project="{Path.Combine(_folder.Root, file)}" />""") is not null);
    }

    // The assembly of the last build may have had nothing for it, and that of an edit has.
    [Theory]
    [InlineData("AfterTargets=\"CoreCompile\"", true)]
    [InlineData("AfterTargets=\"Build\"", false)]
    public void APackageThatRewritesTheAssemblyCounts(string hook, bool counts)
    {
        var file = _folder.Write("packages/some.package/1.0.0/build/some.targets", $"""<Project>{Target(hook, """<Weave File="@(IntermediateAssembly)" />""")}</Project>""");

        Assert.Equal(counts ? $"The target Own in {file} uses the program's assembly." : null, Find($"""<Import Project="{file}" />"""));
    }

    // The packages are not restored yet.
    [Fact]
    public void AProjectMayHaveNoPackageFolder() =>
        Assert.Contains("The target Own in ", Find("<PropertyGroup><NuGetPackageRoot /></PropertyGroup>" + Target("BeforeTargets=\"CoreCompile\"", """<Exec Command="make" />""")), StringComparison.Ordinal);

    [Theory]
    [InlineData("<Project>\n</Project>")]
    // On the same line, by someone who is still typing.
    [InlineData("<Project><Target /></Project>")]
    public void AFileCanChangeDuringTheBuild(string now)
    {
        var file = _folder.Write("app/App.csproj", $"<Project>{Target("BeforeTargets=\"CoreCompile\"", """<Exec Command="make" />""")}</Project>");
        using var projects = new ProjectCollection();
        var project = new Project(file, null, null, projects);
        _folder.Write("app/App.csproj", now);

        Assert.Equal($"{file} changed during the build.", Assert.Throws<IOException>(() => new TargetChecker().Find(project)).Message);
    }

    [Fact]
    public void NeedsAProject() => Assert.Throws<ArgumentNullException>("project", () => new TargetChecker().Find(null!));
}
