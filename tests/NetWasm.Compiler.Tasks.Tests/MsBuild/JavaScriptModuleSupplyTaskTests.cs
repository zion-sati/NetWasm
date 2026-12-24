// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Xml.Linq;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

// A library's JavaScript modules reach the app (merged, with one source per name), every module a reachable
// [JSImport] names is supplied or the build names it, and packing a library declares its modules for consumers.
public sealed class JavaScriptModuleSupplyTaskTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "netwasm-module-supply", Guid.NewGuid().ToString("N"));

    public JavaScriptModuleSupplyTaskTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void AModuleNoItemSuppliesFailsNamingTheModuleAndItsImportingAssemblies()
    {
        var build = new RecordingBuildEngine();
        var task = new NetWasmValidateJavaScriptModuleSupplyTask(new FixedReader(
            Import("chart", "draw", "Charts"),
            Import("chart", "clear", "Dashboard"),
            Import("present", "ok", "App"),
            Import(RuntimeAbi.HostModule, "interop_string_length", null)))
        {
            BuildEngine = build,
            ManifestPath = "interop.json",
            Target = "wasm32",
            Modules = [Item("present.mjs", ("Module", "present"))],
        };

        Assert.False(task.Execute());

        var error = Assert.Single(build.Errors);
        Assert.StartsWith("NWSDK108: [JSImport] methods in 'Charts', 'Dashboard' import module 'chart'", error, StringComparison.Ordinal);
        Assert.Contains("<NetWasmJavaScriptModule Include=\"chart\" HostSupplied=\"true\" />", error, StringComparison.Ordinal);
    }

    [Fact]
    public void HostSuppliedDeclarationsGeneratedClientsAndImportModulesSupplyModules()
    {
        var build = new RecordingBuildEngine();
        var task = new NetWasmValidateJavaScriptModuleSupplyTask(new FixedReader(
            Import("analytics", "track", "App"),
            Import("app.worker", "run", "App"),
            Import("host_ui", "create", "App"),
            Import("bundled", "go", "Lib")))
        {
            BuildEngine = build,
            ManifestPath = "interop.json",
            Target = "wasm32",
            Modules =
            [
                Item("analytics", ("HostSupplied", "true")),
                Item("generated.mjs", ("Module", "app.worker"), ("NetWasmGeneratedWorkerClient", "true")),
                Item("bundled.mjs", ("Module", "bundled")),
            ],
            DeclaredImportModules = [Item("host_ui")],
        };

        Assert.True(task.Execute(), string.Join("\n", build.Errors));
    }

    [Fact]
    public void AnImportWithoutItsDeclaringAssemblyIsStillNamed()
    {
        var build = new RecordingBuildEngine();
        var task = new NetWasmValidateJavaScriptModuleSupplyTask(new FixedReader(Import("chart", "draw", null)))
        {
            BuildEngine = build,
            ManifestPath = "interop.json",
            Target = "wasm32",
        };

        Assert.False(task.Execute());

        Assert.StartsWith("NWSDK108: A reachable [JSImport] import module 'chart'", Assert.Single(build.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnreadableManifestFailsAsTheManifestReaderDoes()
    {
        var build = new RecordingBuildEngine();
        var task = new NetWasmValidateJavaScriptModuleSupplyTask(new ThrowingReader())
        {
            BuildEngine = build,
            ManifestPath = "interop.json",
            Target = "wasm32",
        };

        Assert.False(task.Execute());

        var error = Assert.Single(build.Errors);
        Assert.StartsWith("NWSDK060: System.InvalidOperationException: invalid interop manifest", error, StringComparison.Ordinal);
        Assert.Contains("   at ", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TwoSourcesWithDifferentContentsFailNamingBothOwnersAndFiles()
    {
        var first = File("lib/chart.mjs", "export const a = 1;");
        var second = File("other/chart.mjs", "export const a = 2;");
        var build = new RecordingBuildEngine();
        var task = new NetWasmMergeJavaScriptModulesTask
        {
            BuildEngine = build,
            ProjectOwner = "App",
            Modules =
            [
                Item(first, ("Module", "chart"), ("NetWasmJavaScriptModuleOwner", "Charts")),
                Item(second, ("Module", "chart")),
            ],
        };

        Assert.False(task.Execute());

        Assert.Equal(
            $"NWSDK109: module 'chart' is supplied by both 'Charts' ({first}) and 'App' ({second}), with different contents. A module name must have one source.",
            Assert.Single(build.Errors));
    }

    [Fact]
    public void IdenticalSourcesAreOneModuleAndUnbundledItemsPassThrough()
    {
        var first = File("lib/chart.mjs", "export const a = 1;");
        var copy = File("package/chart.mjs", "export const a = 1;");
        var build = new RecordingBuildEngine();
        var task = new NetWasmMergeJavaScriptModulesTask
        {
            BuildEngine = build,
            ProjectOwner = "App",
            Modules =
            [
                Item(first, ("Module", "chart"), ("NetWasmJavaScriptModuleOwner", "Charts")),
                Item(copy, ("Module", "chart"), ("NetWasmJavaScriptModuleOwner", "Charts.Legacy")),
                Item(first, ("Module", "chart")),
                Item("analytics", ("HostSupplied", "true")),
                Item("analytics", ("HostSupplied", "true")),
                Item("worker.mjs", ("Module", "app.worker"), ("NetWasmGeneratedWorkerClient", "true")),
            ],
        };

        Assert.True(task.Execute(), string.Join("\n", build.Errors));

        Assert.Collection(
            task.MergedModules,
            module => Assert.Equal(first, module.ItemSpec),
            module => Assert.Equal("analytics", module.ItemSpec),
            module => Assert.Equal("analytics", module.ItemSpec),
            module => Assert.Equal("worker.mjs", module.ItemSpec));
    }

    [Fact]
    public void PackingDeclaresEachModuleForConsumersWithThePackageAsOwner()
    {
        var chart = File("src/chart.mjs", "export {};");
        var odd = File("src/odd;name.mjs", "export {};");
        var targetsPath = Path.Combine(_root, "obj", "Charts.targets");
        var task = new NetWasmWriteJavaScriptModulePackageTargetsTask
        {
            BuildEngine = new RecordingBuildEngine(),
            PackageId = "Charts",
            TargetsPath = targetsPath,
            Modules = [Item(chart, ("Module", "chart")), Item(odd, ("Module", "odd$name@1"))],
        };

        Assert.True(task.Execute());

        Assert.Collection(
            task.PackageFiles,
            file =>
            {
                Assert.Equal(chart, file.ItemSpec);
                Assert.Equal("netwasm/modules/01/chart.mjs", file.GetMetadata("PackagePath"));
            },
            file => Assert.Equal("netwasm/modules/02/odd;name.mjs", file.GetMetadata("PackagePath")),
            file =>
            {
                Assert.Equal(targetsPath, file.ItemSpec);
                Assert.Equal("buildTransitive/Charts.targets", file.GetMetadata("PackagePath"));
            });
        var items = XDocument.Load(targetsPath).Descendants("NetWasmJavaScriptModule").ToArray();
        Assert.Collection(
            items,
            item =>
            {
                Assert.Equal("$(MSBuildThisFileDirectory)../netwasm/modules/01/chart.mjs", (string?)item.Attribute("Include"));
                Assert.Equal("chart", (string?)item.Attribute("Module"));
                Assert.Equal("Charts", (string?)item.Attribute("NetWasmJavaScriptModuleOwner"));
            },
            item =>
            {
                // MSBuild reads ; $ and @, so they stay escaped in the targets file.
                Assert.Equal("$(MSBuildThisFileDirectory)../netwasm/modules/02/odd%3Bname.mjs", (string?)item.Attribute("Include"));
                Assert.Equal("odd%24name%401", (string?)item.Attribute("Module"));
            });
        var written = System.IO.File.GetLastWriteTimeUtc(targetsPath);
        Assert.True(task.Execute());
        Assert.Equal(written, System.IO.File.GetLastWriteTimeUtc(targetsPath));
    }

    private string File(string relativePath, string contents)
    {
        // Normalized as MSBuild's FullPath metadata is, which the tasks report.
        var path = Path.GetFullPath(Path.Combine(_root, relativePath));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllText(path, contents);
        return path;
    }

    private static TaskItem Item(string spec, params (string Name, string Value)[] metadata)
    {
        var item = new TaskItem(spec);
        foreach (var (name, value) in metadata)
        {
            item.SetMetadata(name, value);
        }
        return item;
    }

    private static HostInteropImport Import(string module, string name, string? assembly) =>
        new(module, name, [], "void") { DeclaringAssembly = assembly };

    private sealed class FixedReader(params HostInteropImport[] imports) : IHostInteropManifestReader
    {
        public HostInteropManifest Read(string path, string target) =>
            new(2, target, new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [.. imports], []);
    }

    private sealed class ThrowingReader : IHostInteropManifestReader
    {
        public HostInteropManifest Read(string path, string target) =>
            throw new InvalidOperationException("invalid interop manifest");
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
        public bool BuildProjectFile(
            string projectFileName,
            string[] targetNames,
            System.Collections.IDictionary globalProperties,
            System.Collections.IDictionary targetOutputs) => true;
    }
}
