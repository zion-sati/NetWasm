// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

public sealed class NetWasmReadHostInteropManifestTaskTests
{
    [Fact]
    public void ProjectsJavaScriptImportsAndExportsForPublication()
    {
        var reader = new RecordingReader();
        var task = new NetWasmReadHostInteropManifestTask(reader)
        {
            ManifestPath = "interop.json",
            Target = "wasm64",
        };

        Assert.True(task.Execute());

        Assert.Equal("interop.json", reader.Path);
        Assert.Equal("wasm64", reader.Target);
        Assert.Equal(2, task.Imports.Length);
        var import = task.Imports[0];
        Assert.Equal("increment", import.ItemSpec);
        Assert.Equal("consumer.worker", import.GetMetadata("Module"));
        Assert.Equal("increment", import.GetMetadata("Function"));
        Assert.Equal("[\"i32\"]", import.GetMetadata("Parameters"));
        Assert.Equal("i32", import.GetMetadata("Result"));
        Assert.Equal(string.Empty, import.GetMetadata("AsyncReturn"));
        Assert.Equal("Consumer", import.GetMetadata("DeclaringAssembly"));
        // A second method that imports the function.
        var overload = task.Imports[1];
        Assert.Equal(("increment#1", "increment"), (overload.ItemSpec, overload.GetMetadata("Function")));
        Assert.Equal(string.Empty, overload.GetMetadata("DeclaringAssembly"));
        Assert.Collection(
            task.Exports,
            export =>
            {
                Assert.Equal("add", export.GetMetadata("Name"));
                Assert.Equal("[\"i32\",\"i32\"]", export.GetMetadata("Parameters"));
                Assert.Equal("[\"left\",\"right\"]", export.GetMetadata("ParameterNames"));
                Assert.Equal("[true,false]", export.GetMetadata("NonNullableParameters"));
                Assert.Equal("true", export.GetMetadata("NonNullableResult"));
                Assert.Equal("i32", export.GetMetadata("Result"));
                Assert.Equal(string.Empty, export.GetMetadata("AsyncReturn"));
            },
            export =>
            {
                Assert.Equal("read", export.GetMetadata("Name"));
                Assert.Equal("[]", export.GetMetadata("Parameters"));
                Assert.Equal("[]", export.GetMetadata("ParameterNames"));
                Assert.Equal("[]", export.GetMetadata("NonNullableParameters"));
                Assert.Equal("false", export.GetMetadata("NonNullableResult"));
                Assert.Equal("i64", export.GetMetadata("Result"));
                Assert.Equal("task", export.GetMetadata("AsyncReturn"));
            });
        // Each module a JSHost.ImportAsync call names, once; a computed name names none.
        Assert.Equal(["extra", "gauges"], task.ModuleImports.Select(item => item.ItemSpec).ToArray());
    }

    [Fact]
    public void FailureClearsOutputsAndReportsStableDiagnostic()
    {
        var build = new RecordingBuildEngine();
        var task = new NetWasmReadHostInteropManifestTask(new ThrowingReader())
        {
            BuildEngine = build,
            ManifestPath = "interop.json",
            Target = "wasm32",
        };

        Assert.False(task.Execute());

        Assert.Empty(task.Imports);
        Assert.Empty(task.Exports);
        Assert.Contains("NWSDK060", Assert.Single(build.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void ConstructorRejectsMissingCapabilityAndComposesDefaults()
    {
        Assert.Throws<ArgumentNullException>(() => new NetWasmReadHostInteropManifestTask(null!));
        Assert.NotNull(new NetWasmReadHostInteropManifestTask());
    }

    private sealed class RecordingReader : IHostInteropManifestReader
    {
        public string? Path { get; private set; }
        public string? Target { get; private set; }

        public HostInteropManifest Read(string path, string target)
        {
            Path = path;
            Target = target;
            return new(1, target, new(0, 1, 0), new(8, 8, 16, 8, 16, 0, 8),
            [
                new(RuntimeAbi.HostModule, "interop_string_length", ["i32"], "i32"),
                new("consumer.worker", "increment", ["i32"], "i32") { DeclaringAssembly = "Consumer" },
                new("consumer.worker", "increment#1", ["f64"], "f64") { Function = "increment" },
            ],
            [
                new("add", ["i32", "i32"], "i32")
                {
                    ParameterNames = ["left", "right"], NonNullableParameters = [true, false], NonNullableResult = true,
                },
                new("read", [], "i64") { AsyncReturn = "task", ParameterNames = default, NonNullableParameters = default },
            ])
            {
                ImportModules = ["host_ui"],
                ModuleImports =
                [
                    new("gauges", "../_content/Gauges/gauges.js", "Gauge::Read (IL_0000)"),
                    new("extra", null, "Gauge::Label (IL_0004)"),
                    new("gauges", "./gauges.js", "Gauge::Again (IL_0002)"),
                    new(null, "./named.js", "App::Named (IL_0006)"),
                ],
            };
        }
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
