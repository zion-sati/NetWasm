// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

// A module a reachable JSHost.ImportAsync call names is bound from the file its URL names: a package's static web
// asset, a referenced project's web root or the app's own. A name the project supplies needs no URL, and a name or URL
// the build cannot know fails, naming the call.
public sealed class StaticWebAssetModuleTaskTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "netwasm-static-web-asset-modules", Guid.NewGuid().ToString("N"));

    public StaticWebAssetModuleTaskTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void APackagesStaticWebAssetIsBoundUnderTheCallsName()
    {
        var file = Write("package/staticwebassets/charts.js");
        var (task, build) = Create(
            [Import("charts", "../_content/Example.Charts/charts.js?v=2#top")],
            staticWebAssets: [Item(file, ("BasePath", "_content/Example.Charts"), ("RelativePath", "charts#[.{fingerprint}]?.js"), ("SourceId", "Example.Charts"))]);

        Assert.True(task.Execute(), string.Join("\n", build.Errors));

        var module = Assert.Single(task.ResolvedModules);
        Assert.Equal(file, module.ItemSpec);
        Assert.Equal("charts", module.GetMetadata("Module"));
        Assert.Equal("Example.Charts", module.GetMetadata("NetWasmJavaScriptModuleOwner"));
    }

    [Fact]
    public void AReferencedProjectsWebRootAndTheAppsOwnServeTheirFiles()
    {
        var library = Write("lib/wwwroot/js/lib.mjs");
        var own = Write("app/wwwroot/main.js");
        var (task, build) = Create(
            [Import("lib", "/_content/Lib/js/lib.mjs"), Import("main", "./main.js"), Import("main", "../main.js")],
            projectWebRoots: [Item(Path.Combine(_root, "lib/wwwroot"), ("BasePath", "_content/Lib"), ("Owner", "Lib"))],
            appWebRoot: Path.Combine(_root, "app/wwwroot"));

        Assert.True(task.Execute(), string.Join("\n", build.Errors));

        Assert.Equal(
            [("lib", library, "Lib"), ("main", own, "App")],
            task.ResolvedModules.Select(module => (module.GetMetadata("Module"), module.ItemSpec, module.GetMetadata("NetWasmJavaScriptModuleOwner"))).ToArray());
    }

    [Fact]
    public void ANameTheProjectSuppliesNeedsNoUrl()
    {
        var (task, build) = Create(
            [Import("bundled", null), Import("hosted", "https://cdn.example/hosted.js"), Import("declared", null)],
            modules: [Item("bundled.mjs", ("Module", "bundled")), Item("hosted", ("HostSupplied", "true"))],
            declared: [Item("declared")]);

        Assert.True(task.Execute(), string.Join("\n", build.Errors));
        Assert.Empty(task.ResolvedModules);
    }

    [Fact]
    public void ANameThatIsNotAConstantFailsNamingTheCall()
    {
        var (task, build) = Create([new HostInteropModuleImport(null, "./x.js", "App::Load (IL_0004)")]);

        Assert.False(task.Execute());

        var error = Assert.Single(build.Errors);
        Assert.StartsWith("NWSDK111: JSHost.ImportAsync in App::Load (IL_0004)", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "from a URL that is not a constant")]
    [InlineData("https://cdn.example/x.js", "which is not a path in the app")]
    [InlineData("../_content/Missing/x.js", "no package or referenced project serves 'x.js' under '_content/Missing'")]
    [InlineData("./absent.js", "the app has no file 'absent.js'")]
    public void AnUnsuppliedModuleTheBuildCannotFindFailsNamingTheCallAndTheUrl(string? url, string reason)
    {
        var (task, build) = Create([Import("x", url)], appWebRoot: Path.Combine(_root, "app/wwwroot"));

        Assert.False(task.Execute());

        var error = Assert.Single(build.Errors);
        Assert.StartsWith("NWSDK112: JSHost.ImportAsync in App::Run (IL_0000) imports module 'x'", error, StringComparison.Ordinal);
        Assert.Contains(reason, error, StringComparison.Ordinal);
        Assert.Contains("HostSupplied=\"true\"", error, StringComparison.Ordinal);
    }

    [Fact]
    public void OneNameBoundToTwoFilesFails()
    {
        Write("app/wwwroot/a.js");
        Write("app/wwwroot/b.js");
        var (task, build) = Create([Import("x", "./a.js"), Import("x", "./b.js")], appWebRoot: Path.Combine(_root, "app/wwwroot"));

        Assert.False(task.Execute());

        var error = Assert.Single(build.Errors);
        Assert.StartsWith("NWSDK109: JSHost.ImportAsync binds module 'x' to two files: './a.js'", error, StringComparison.Ordinal);
    }

    [Fact]
    public void AProgramWithoutImportsBindsNothing()
    {
        var (task, build) = Create([]);

        Assert.True(task.Execute());
        Assert.Empty(task.ResolvedModules);
        Assert.Empty(build.Errors);
    }

    [Theory]
    [InlineData("../_content/A/b.js?x=1#y", "_content/A/b.js")]
    [InlineData("./_content/A/b.js", "_content/A/b.js")]
    [InlineData("/x/../y.js", "y.js")]
    [InlineData("main%20file.js", "main file.js")]
    [InlineData("https://a.example/b.js", null)]
    [InlineData("//cdn.example/b.js", null)]
    [InlineData("data:text/javascript,export{}", null)]
    [InlineData("./", null)]
    public void AUrlNamesAPathFromTheSitesRoot(string url, string? path) =>
        Assert.Equal(path, NetWasmResolveStaticWebAssetModulesTask.WebPath(url));

    [Theory]
    [InlineData("charts#[.{fingerprint}]?.js", "charts.js")]
    [InlineData("js/charts#[.{fingerprint}]!.mjs", "js/charts.mjs")]
    [InlineData("css\\site.css", "css/site.css")]
    public void AStaticWebAssetsPathIgnoresItsFingerprintPattern(string relativePath, string path) =>
        Assert.Equal(path, NetWasmResolveStaticWebAssetModulesTask.AssetPath(relativePath));

    private static (NetWasmResolveStaticWebAssetModulesTask Task, RecordingBuildEngine Build) Create(
        HostInteropModuleImport[] imports,
        ITaskItem[]? modules = null,
        ITaskItem[]? declared = null,
        ITaskItem[]? staticWebAssets = null,
        ITaskItem[]? projectWebRoots = null,
        string appWebRoot = "")
    {
        var build = new RecordingBuildEngine();
        return (new NetWasmResolveStaticWebAssetModulesTask(new FixedReader(imports))
        {
            BuildEngine = build,
            ManifestPath = "interop.json",
            Target = "wasm32",
            Modules = modules ?? [],
            DeclaredImportModules = declared ?? [],
            StaticWebAssets = staticWebAssets ?? [],
            ProjectWebRoots = projectWebRoots ?? [],
            AppWebRoot = appWebRoot,
            ProjectOwner = "App",
        }, build);
    }

    private string Write(string relativePath)
    {
        // Normalized as the task's resolved paths are.
        var path = Path.GetFullPath(Path.Combine(_root, relativePath));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "export function run() { return 1; }\n");
        return path;
    }

    private static HostInteropModuleImport Import(string module, string? url) => new(module, url, "App::Run (IL_0000)");

    private static TaskItem Item(string spec, params (string Name, string Value)[] metadata)
    {
        var item = new TaskItem(spec);
        foreach (var (name, value) in metadata) item.SetMetadata(name, value);
        return item;
    }

    private sealed class FixedReader(HostInteropModuleImport[] imports) : IHostInteropManifestReader
    {
        public HostInteropManifest Read(string path, string target) =>
            new(2, target, new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], []) { ModuleImports = [.. imports] };
    }

    private sealed class RecordingBuildEngine : IBuildEngine
    {
        public List<string> Errors { get; } = [];
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public int ColumnNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => string.Empty;
        public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e.Message ?? string.Empty);
        public void LogWarningEvent(BuildWarningEventArgs e) { }
        public void LogMessageEvent(BuildMessageEventArgs e) { }
        public void LogCustomEvent(CustomBuildEventArgs e) { }
        public bool BuildProjectFile(string projectFileName, string[] targetNames, IDictionary globalProperties, IDictionary targetOutputs) => true;
    }
}
