// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Hosting.Build.Deployment;
using NetWasm.Hosting.Build.Digests;
using NetWasm.Hosting.Build.MsBuild;
using NetWasm.Hosting.Deployment;

namespace NetWasm.Hosting.Build.Tests;

public sealed class NetWasmWriteDeploymentTaskTests
{
    [Fact]
    public void ThePublishedFilesCarryTheirDigestsAndSizes()
    {
        using var directory = TemporaryDirectory.Create();
        var task = CreateTask(directory.Path, new NetWasmWriteDeploymentTask());

        Assert.True(task.Execute());

        var published = Assert.Single(task.PublishedFiles);
        Assert.Equal(
            ("App.wasm", "application", "4", Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData([0, 97, 115, 109]))),
            (published.GetMetadata("RelativePath"), published.GetMetadata("Role"), published.GetMetadata("Size"), published.GetMetadata("Sha256")));
        Assert.Equal(64, task.BuildFingerprint.Length);
        Assert.Equal(64, task.ManifestSha256.Length);
    }

    // The second write keeps the file's size and time, so only a build that reads it again sees it.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void AHotReloadBuildDoesNotReadAFileThatDidNotChangeAgain(bool remembers, bool same)
    {
        using var directory = TemporaryDirectory.Create();
        string Digest(byte last)
        {
            var task = CreateTask(directory.Path, new NetWasmWriteDeploymentTask());
            (task.FileDigestNotesPath, task.CopyArtifacts) = (remembers ? Path.Combine(directory.Path, "notes", "digests.json") : null, false);
            File.WriteAllBytes(task.Artifacts[0].ItemSpec, [0, 97, 115, last]);
            File.SetLastWriteTimeUtc(task.Artifacts[0].ItemSpec, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
            Assert.True(task.Execute());
            return Assert.Single(task.PublishedFiles).GetMetadata("Sha256");
        }

        Assert.Equal(same, Digest(1) == Digest(2));
    }

    [Theory]
    [InlineData("component", DeploymentKind.Component)]
    [InlineData("raw", DeploymentKind.Raw)]
    [InlineData("browser", DeploymentKind.Browser)]
    public void TheRequestHasTheItemsValues(string kind, DeploymentKind expected)
    {
        using var directory = TemporaryDirectory.Create();
        var writer = new FailingWriter();
        var task = CreateTask(directory.Path, new NetWasmWriteDeploymentTask(writer, new Keeper()));
        task.DeploymentKind = kind;
        task.Artifacts[0].SetMetadata("SchemaVersion", "3");
        task.RuntimeFeatures = [new TaskItem("threads")];
        task.RequiredImportModules = [new TaskItem("wasi:cli/run@0.3.2")];
        task.RequiredImports = [Function("wasi:cli/run@0.3.2", "run", "[\"i32\"]", "[]")];

        Assert.False(task.Execute());

        Assert.Equal(expected, writer.Request!.DeploymentKind);
        Assert.Equal(3, Assert.Single(writer.Request.Artifacts).SchemaVersion);
        Assert.Equal(["threads"], writer.Request.RuntimeFeatures.ToArray());
        Assert.Equal(["wasi:cli/run@0.3.2"], writer.Request.RequiredImportModules.ToArray());
        var function = Assert.Single(writer.Request.RequiredImports);
        Assert.Equal(("wasi:cli/run@0.3.2", "run"), (function.Interface, function.Name));
        Assert.Equal(["i32"], function.Parameters.ToArray());
        Assert.Contains("writer failed", Assert.Single(((RecordingBuildEngine)task.BuildEngine).Errors), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("other", "[]", "DeploymentKind must be")]
    [InlineData("raw", "null", "must be JSON arrays")]
    [InlineData("raw", "[null]", "cannot contain null")]
    public void AnInvalidInputFailsTheBuild(string kind, string parameters, string message)
    {
        using var directory = TemporaryDirectory.Create();
        var task = CreateTask(directory.Path, new NetWasmWriteDeploymentTask());
        task.DeploymentKind = kind;
        task.Exports = [Function("", "run", parameters, "[]")];

        Assert.False(task.Execute());

        var error = Assert.Single(((RecordingBuildEngine)task.BuildEngine).Errors);
        Assert.StartsWith("NWSDK043: ", error, StringComparison.Ordinal);
        Assert.Contains(message, error, StringComparison.Ordinal);
        Assert.Empty(task.PublishedFiles);
    }

    [Fact]
    public void AnImportWithoutAVersionIsNamed()
    {
        using var directory = TemporaryDirectory.Create();
        var task = CreateTask(directory.Path, new NetWasmWriteDeploymentTask());
        task.RequiredImportModules = [new TaskItem("example:reports/notifications")];

        Assert.False(task.Execute());

        Assert.StartsWith("NWSDK043: The program imports from 'example:reports/notifications', which has no version",
            Assert.Single(((RecordingBuildEngine)task.BuildEngine).Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("writer", () => new NetWasmWriteDeploymentTask(null!, new Keeper()));
        Assert.Throws<ArgumentNullException>("digests", () => new NetWasmWriteDeploymentTask(new FailingWriter(), null!));
    }

    private static NetWasmWriteDeploymentTask CreateTask(string directory, NetWasmWriteDeploymentTask task)
    {
        var program = Path.Combine(directory, "program.wasm");
        File.WriteAllBytes(program, [0, 97, 115, 109]);
        var artifact = new TaskItem(program);
        artifact.SetMetadata("RelativePath", "App.wasm");
        artifact.SetMetadata("Role", "application");
        artifact.SetMetadata("MediaType", "application/wasm");
        const string Version = "1.0.0";
        task.BuildEngine = new RecordingBuildEngine();
        task.ManifestPath = Path.Combine(directory, "site", "deployment.json");
        task.DeploymentRoot = Path.Combine(directory, "site");
        task.SemanticBuildId = new string('a', 64);
        task.DeploymentKind = "raw";
        task.Profile = "netwasm0.1";
        task.Target = "wasm32";
        task.FeatureSet = "default";
        task.ExecutionContract = "netwasm:browser/jsexport@1.0.0";
        (task.SdkVersion, task.CompilerVersion, task.RuntimeVersion) = (Version, Version, Version);
        (task.RuntimeAbiVersion, task.HostingVersion, task.ToolchainVersion) = (Version, Version, Version);
        task.Artifacts = [artifact];
        return task;
    }

    private static TaskItem Function(string interfaceName, string name, string parameters, string results)
    {
        var item = new TaskItem(name);
        item.SetMetadata("Interface", interfaceName);
        item.SetMetadata("Name", name);
        item.SetMetadata("Parameters", parameters);
        item.SetMetadata("Results", results);
        return item;
    }

    private sealed class Keeper : IFileDigestKeeper
    {
        public void Keep() => throw new NotSupportedException();
    }

    private sealed class FailingWriter : IDeploymentBuildWriter
    {
        public DeploymentBuildRequest? Request { get; private set; }

        public DeploymentBuildResult Write(DeploymentBuildRequest request)
        {
            Request = request;
            throw new InvalidOperationException("writer failed");
        }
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
