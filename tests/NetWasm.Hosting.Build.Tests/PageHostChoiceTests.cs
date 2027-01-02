// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

public sealed class PageHostChoiceTests
{
    private static readonly PageHostEntryRequest Host = new("/hosting", "/entry.mjs", [], [], [], "/program.mjs");
    private static readonly PageModuleRequest Module =
        new("netwasm.page.mjs", "/App.mjs", "/App.d.mts", [], [new("App.wasm", "program", "aa", 1)]);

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
        IPageHostSourceWriter[] writers = [new GeneratedPageHostWriter("host-page-browser.mjs", loadsMounting: true),
            new GeneratedPageHostWriter("host-page-node.mjs", loadsMounting: false), new CustomHostSourceWriter(), new CommandHostSourceWriter()];
        Assert.All(writers, writer =>
        {
            var source = writer.Write(Host with { FileMounts = fileMounts });
            string[] lines = ["-file-mounts.mjs\";", "openInPlace: null", "export const { mount, unmount, sync } = fileMounts;", "hostFiles: fileMounts.hostFiles,"];
            Assert.All(lines, line => Assert.Equal(fileMounts, source.Contains(line, StringComparison.Ordinal)));
        });
    }

    // A site has the file beside the host. A custom host's module, and Node.js code's, are single files that load nothing.
    [Fact]
    public void OnlyAHostOnASiteLoadsTheCodeThatMounts()
    {
        const string load = "attempt => import(new URL(\"./netwasm.file-mounting.mjs\", import.meta.url).href + (attempt === 0 ? \"\" : `?${attempt}`)));";
        var request = Host with { FileMounts = true };
        IPageHostSourceWriter[] onASite = [new GeneratedPageHostWriter("host-page-browser.mjs", loadsMounting: true), new CommandHostSourceWriter()];
        Assert.All(onASite, writer =>
        {
            var source = writer.Write(request);
            Assert.Contains(load, source, StringComparison.Ordinal);
            Assert.Contains("import { createLoadedFileMounts } from ", source, StringComparison.Ordinal);
            Assert.Contains("/hosting/loaded-file-mounts.mjs\";", source, StringComparison.Ordinal);
            Assert.DoesNotContain("browser-file-mounts.mjs", source, StringComparison.Ordinal);
            BrowserApiBindings.AssertNoneAtImport(source);
        });
        IPageHostSourceWriter[] alone = [new GeneratedPageHostWriter("host-page-node.mjs", loadsMounting: false), new CustomHostSourceWriter()];
        Assert.All(alone, writer =>
        {
            var source = writer.Write(request);
            Assert.DoesNotContain("import(", source, StringComparison.Ordinal);
            Assert.Contains("import { createBrowserFileMounts } from ", source, StringComparison.Ordinal);
            Assert.Contains("/hosting/browser-file-mounts.mjs\";", source, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyASplitProgramsCustomHostTakesAPieceLoader(bool split)
    {
        var source = new CustomHostSourceWriter().Write(Host with { LazyPieces = split });
        string[] lines = ["import { takePieceLoader } from ", "/host-given-pieces.mjs\";", "  takePieceLoader,"];
        Assert.All(lines, line => Assert.Equal(split, source.Contains(line, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyABuildWithStackTraceNamesGetsTheirReader(bool names)
    {
        IPageHostSourceWriter[] writers = [new GeneratedPageHostWriter("host-page-browser.mjs", loadsMounting: true), new CustomHostSourceWriter(), new CommandHostSourceWriter()];
        Assert.All(writers, writer =>
        {
            var source = writer.Write(Host with { StackTraceNames = names });
            string[] lines = ["import { readOptionalStackTraceSymbols as readStackTraceNames } from ", "/optional-symbol-sidecars.mjs\";", "  readStackTraceNames,"];
            Assert.All(lines, line => Assert.Equal(names, source.Contains(line, StringComparison.Ordinal)));
        });
    }

    [Theory]
    [InlineData("")]
    [InlineData("json")]
    [InlineData("symbols")]
    public void AHostGetsTheReaderOfTheTypeNamesItsBuildPublishes(string published)
    {
        IPageHostSourceWriter[] writers = [new GeneratedPageHostWriter("host-page-browser.mjs", loadsMounting: true), new CustomHostSourceWriter(), new CommandHostSourceWriter()];
        Assert.All(writers, writer =>
        {
            var source = writer.Write(Host with { TypeNames = TypeNameReader.For(published) });
            Assert.Equal(published == "json", source.Contains("import { readTypeNames as readTypeNames } from ", StringComparison.Ordinal));
            Assert.Equal(published == "json", source.Contains("/type-name-reader.mjs\";", StringComparison.Ordinal));
            Assert.Equal(published == "symbols", source.Contains("import { readTypeSymbols as readTypeNames } from ", StringComparison.Ordinal));
            Assert.Equal(published == "symbols", source.Contains("/symbol-sidecar-reader.mjs\";", StringComparison.Ordinal));
            Assert.Equal(published.Length != 0, source.Contains("  readTypeNames,", StringComparison.Ordinal));
        });
    }

    [Fact]
    public void OtherTypeNamesAreRejected() =>
        Assert.Throws<InvalidTaskInputException>(() => TypeNameReader.For("xml"));

    // Its loader reads the names itself.
    [Fact]
    public void ALocalHostGetsNoReaderOfStackTraceNames() =>
        Assert.DoesNotContain("readStackTraceNames", new LocalHostSourceWriter().Write(Host with { StackTraceNames = true }), StringComparison.Ordinal);

    [Fact]
    public void ALocalHostGetsNoReaderOfTypeNames() =>
        Assert.DoesNotContain("readTypeNames", new LocalHostSourceWriter().Write(Host with { TypeNames = TypeNameReader.Symbols }), StringComparison.Ordinal);

    [Fact]
    public void APieceIsListedButNotDownloadedAtTheStart()
    {
        var build = new ListedPageBuildWriter(new HostFileListWriter()).Write(Module with
        {
            HostFiles = [new("App.wasm", "program", "aa", 1), new("App.reports.lazy.wasm", "lazy-piece", "bb", 2)],
        });
        Assert.Contains("{ name: \"App.reports.lazy.wasm\", kind: \"lazy-piece\", sha256: \"bb\" }", build.Source, StringComparison.Ordinal);
        Assert.Equal(["App.wasm"], build.Downloads.Select(file => file.Name));
    }

    [Fact]
    public void AHotReloadBuildChoosesTheLatestFiles()
    {
        var writer = new PageModuleBuildWriter(new Named("listed"), new Named("latest"));
        Assert.Equal("listed", writer.Write(Module).Name);
        Assert.Equal("latest", writer.Write(Module with { OpensLatestBuild = true }).Name);
    }

    [Fact]
    public void MissingValuesAreRejected()
    {
        var named = new Named("a writer");
        Assert.Throws<ArgumentNullException>("listed", () => new PageModuleBuildWriter(null!, named));
        Assert.Throws<ArgumentNullException>("latest", () => new PageModuleBuildWriter(named, null!));
        IPageHostSourceWriter[] hosts = [new GeneratedPageHostWriter("host.mjs", loadsMounting: true), new CustomHostSourceWriter(),
            new PlatformHostSourceWriter(new Dictionary<PageHostPlatform, IPageHostSourceWriter>())];
        Assert.All(hosts, writer => Assert.Throws<ArgumentNullException>("request", () => writer.Write(null!)));
        IPageModuleBuildWriter[] builds =
            [new PageModuleBuildWriter(named, named), new ListedPageBuildWriter(new HostFileListWriter()), new LatestPageBuildWriter()];
        Assert.All(builds, writer => Assert.Throws<ArgumentNullException>("request", () => writer.Write(null!)));
        Assert.Throws<ArgumentNullException>("root", () => new GeneratedPageHostWriter(null!, loadsMounting: true));
        Assert.Throws<ArgumentNullException>("writers", () => new PlatformHostSourceWriter(null!));
    }

    private sealed class Named(string name) : IPageHostSourceWriter, IPageModuleBuildWriter
    {
        string IPageHostSourceWriter.Write(PageHostEntryRequest request) => name;

        PageModuleBuild IPageModuleBuildWriter.Write(PageModuleRequest request) => new("", name, []);
    }
}
