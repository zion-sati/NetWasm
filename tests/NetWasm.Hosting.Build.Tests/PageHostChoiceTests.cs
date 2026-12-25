// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

// A program's host is generated or general, and its module describes the build to that one.
public sealed class PageHostChoiceTests
{
    private static readonly PageHostEntryRequest Host = new("/hosting", "/entry.mjs", [], [], [], [], "denyAll", false, [], false);
    private static readonly PageModuleRequest Module =
        new("netwasm.page.mjs", new string('1', 64), new string('2', 64), "/App.mjs", "/App.d.mts", []);

    [Fact]
    public void AProgramModuleChoosesTheGeneratedHost()
    {
        var writer = new PageHostSourceWriter(new Named("general"), new Named("generated"));
        Assert.Equal("general", writer.Write(Host));
        Assert.Equal("generated", writer.Write(Host with { ProgramPath = "/program.mjs" }));
    }

    [Fact]
    public void TheGeneratedHostIsTheOneForItsPlatform()
    {
        var writer = new PlatformHostSourceWriter(new Dictionary<PageHostPlatform, IPageHostSourceWriter>
        {
            [PageHostPlatform.Browser] = new Named("browser"),
            [PageHostPlatform.Custom] = new Named("custom"),
        });
        Assert.Equal("browser", writer.Write(Host));
        Assert.Equal("custom", writer.Write(Host with { Platform = PageHostPlatform.Custom }));
        Assert.Throws<ArgumentException>("request", () => writer.Write(Host with { Platform = PageHostPlatform.Node }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyAProgramThatUsesFilesGetsAFileSystem(bool fileMounts)
    {
        IPageHostSourceWriter[] writers = [new GeneratedPageHostWriter("host-page-browser.mjs"), new CustomHostSourceWriter(), new CommandHostSourceWriter()];
        Assert.All(writers, writer =>
        {
            var source = writer.Write(Host with { ProgramPath = "/program.mjs", FileMounts = fileMounts });
            string[] lines = ["/browser-file-mounts.mjs\";", "export const { mount, unmount, sync } = fileMounts;", "hostFiles: fileMounts.hostFiles,"];
            Assert.All(lines, line => Assert.Equal(fileMounts, source.Contains(line, StringComparison.Ordinal)));
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyASplitProgramsCustomHostTakesAPieceLoader(bool split)
    {
        var source = new CustomHostSourceWriter().Write(Host with { ProgramPath = "/program.mjs", LazyPieces = split });
        string[] lines = ["import { takePieceLoader } from ", "/host-given-pieces.mjs\";", "  takePieceLoader,"];
        Assert.All(lines, line => Assert.Equal(split, source.Contains(line, StringComparison.Ordinal)));
    }

    [Fact]
    public void APieceIsListedButNotDownloadedAtTheStart()
    {
        var build = new ListedPageBuildWriter(new HostFileListWriter()).Write(Module with
        {
            HostFiles = [new("App.wasm", "program", "aa", 1), new("App.reports.lazy.wasm", "lazy-piece", "bb", 2)],
        });
        Assert.Contains("{ name: \"App.reports.lazy.wasm\", kind: \"lazy-piece\", sha256: \"bb\" }", build.Source, StringComparison.Ordinal);
        Assert.Equal(["App.wasm"], build.Downloads);
    }

    [Fact]
    public void AListOfFilesChoosesTheGeneratedHostsDescription()
    {
        var writer = new PageModuleBuildWriter(new Named("manifest"), new Named("listed"), new Named("latest"), new Named("latest files"));
        Assert.Equal("manifest", writer.Write(Module).Name);
        Assert.Equal("listed", writer.Write(Module with { HostFiles = [] }).Name);
        Assert.Equal("latest", writer.Write(Module with { OpensLatestBuild = true }).Name);
        Assert.Equal("latest files", writer.Write(Module with { OpensLatestBuild = true, HostFiles = [] }).Name);
    }

    [Fact]
    public void MissingValuesAreRejected()
    {
        var named = new Named("a writer");
        Assert.Throws<ArgumentNullException>("general", () => new PageHostSourceWriter(null!, named));
        Assert.Throws<ArgumentNullException>("generated", () => new PageHostSourceWriter(named, null!));
        Assert.Throws<ArgumentNullException>("manifest", () => new PageModuleBuildWriter(null!, named, named, named));
        Assert.Throws<ArgumentNullException>("listed", () => new PageModuleBuildWriter(named, null!, named, named));
        Assert.Throws<ArgumentNullException>("latest", () => new PageModuleBuildWriter(named, named, null!, named));
        Assert.Throws<ArgumentNullException>("latestFiles", () => new PageModuleBuildWriter(named, named, named, null!));
        Assert.Throws<ArgumentException>("name", () => new LatestPageBuildWriter(" "));
        IPageHostSourceWriter[] hosts = [new PageHostSourceWriter(named, named), new GeneralPageHostWriter(), new GeneratedPageHostWriter("host.mjs"),
            new CustomHostSourceWriter(), new PlatformHostSourceWriter(new Dictionary<PageHostPlatform, IPageHostSourceWriter>())];
        Assert.All(hosts, writer => Assert.Throws<ArgumentNullException>("request", () => writer.Write(null!)));
        IPageModuleBuildWriter[] builds =
        [
            new PageModuleBuildWriter(named, named, named, named), new ManifestPageBuildWriter(), new ListedPageBuildWriter(new HostFileListWriter()),
            new LatestPageBuildWriter("startup"),
        ];
        Assert.All(builds, writer => Assert.Throws<ArgumentNullException>("request", () => writer.Write(null!)));
        Assert.Throws<ArgumentNullException>(() => new GeneratedPageHostWriter("host.mjs").Write(Host));
        Assert.Throws<ArgumentNullException>(() => new CustomHostSourceWriter().Write(Host));
        Assert.Throws<ArgumentNullException>("root", () => new GeneratedPageHostWriter(null!));
        Assert.Throws<ArgumentNullException>("writers", () => new PlatformHostSourceWriter(null!));
        Assert.Throws<ArgumentException>("request", () => new ListedPageBuildWriter(new HostFileListWriter()).Write(Module));
    }

    private sealed class Named(string name) : IPageHostSourceWriter, IPageModuleBuildWriter
    {
        string IPageHostSourceWriter.Write(PageHostEntryRequest request) => name;

        PageModuleBuild IPageModuleBuildWriter.Write(PageModuleRequest request) => new("", name, []);
    }
}
