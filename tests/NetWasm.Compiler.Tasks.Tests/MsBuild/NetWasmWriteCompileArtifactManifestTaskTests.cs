// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.MsBuild;
using NetWasm.Hosting.Build.Digests;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

public sealed class NetWasmWriteCompileArtifactManifestTaskTests
{
    [Fact]
    public void DefaultConstructorComposesTheProductionCapabilities() =>
        Assert.IsAssignableFrom<ITask>(new NetWasmWriteCompileArtifactManifestTask());

    [Fact]
    public void WritesTheManifestAndPublishesResolvedMetadata()
    {
        var manifest = new CompilerArtifactManifest(
            1, "build-id", "netwasm0.1", "wasm64", "none", "sdk", "compiler", "abi", "runtime", [],
            [new("CoreModule", "core.wasm", "application/wasm", "digest", 1, "wasm64", "netwasm0.1", "build-id")]);
        var result = new CompilerArtifactManifestBuildResult(
            manifest,
            [new("application.core.wasm", manifest.Artifacts[0])]);
        var requests = new RecordingManifestRequestBuilder();
        var writer = new RecordingManifestWriter();
        var task = CreateTask(requests, new RecordingManifestBuilder(result), writer);
        task.NativeCallbackObjectPath = Path.Combine(Path.GetTempPath(), $"absent-{Guid.NewGuid():N}.o");

        Assert.True(task.Execute());

        Assert.Empty(requests.Input!.Artifacts);
        Assert.Same(manifest, writer.Request!.Manifest);
        Assert.Equal(task.ArtifactManifestPath, writer.Request.Path);
        Assert.Equal("build-id", task.SemanticBuildId);
        var resolved = Assert.Single(task.ResolvedArtifacts);
        Assert.Equal("CoreModule", resolved.GetMetadata("Kind"));
        Assert.Equal("application.core.wasm", resolved.GetMetadata("RelativePath"));
        Assert.Equal("core.wasm", resolved.GetMetadata("ManifestPath"));
        Assert.Equal("digest", resolved.GetMetadata("Digest"));
        Assert.Equal("PreserveNewest", resolved.GetMetadata("CopyToPublishDirectory"));
    }

    [Fact]
    public void RecordsTheCallbackObjectNwcWroteAsAnInternalArtifact()
    {
        var callbacks = Path.Combine(Path.GetTempPath(), $"netwasm-callbacks-{Guid.NewGuid():N}.o");
        File.WriteAllBytes(callbacks, [0]);
        try
        {
            var requests = new RecordingManifestRequestBuilder();
            var task = CreateTask(requests, new RecordingManifestBuilder(EmptyResult()), new RecordingManifestWriter());
            task.NativeCallbackObjectPath = callbacks;

            Assert.True(task.Execute());

            var artifact = Assert.Single(requests.Input!.Artifacts);
            Assert.Equal(callbacks, artifact.ItemSpec);
            Assert.Equal("NativeCallbackSupportObject", artifact.GetMetadata("Kind"));
            Assert.Equal("application/wasm", artifact.GetMetadata("MediaType"));
            Assert.Equal("Never", artifact.GetMetadata("CopyToPublishDirectory"));
        }
        finally
        {
            File.Delete(callbacks);
        }
    }

    [Fact]
    public void LeavesOutAnUnnamedCallbackObject()
    {
        var requests = new RecordingManifestRequestBuilder();
        var task = CreateTask(requests, new RecordingManifestBuilder(EmptyResult()), new RecordingManifestWriter());

        Assert.True(task.Execute());

        Assert.Empty(requests.Input!.Artifacts);
    }

    [Fact]
    public void ReportsAFailureWithItsStackTrace()
    {
        var build = new RecordingBuildEngine();
        var task = CreateTask(
            new RecordingManifestRequestBuilder(), new ThrowingManifestBuilder(), new RecordingManifestWriter());
        task.BuildEngine = build;

        Assert.False(task.Execute());

        var error = Assert.Single(build.Errors).Message;
        Assert.StartsWith("System.InvalidOperationException: manifest failure", error, StringComparison.Ordinal);
        Assert.Contains("   at ", error, StringComparison.Ordinal);
    }

    // The second write keeps the file's size and time, so only a build that reads it again sees it.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void AHotReloadBuildDoesNotReadAFileThatDidNotChangeAgain(bool remembers, bool same)
    {
        var directory = Directory.CreateTempSubdirectory("netwasm-digests-").FullName;
        try
        {
            var module = Path.Combine(directory, "app.core.wasm");
            string Digest(string content)
            {
                File.WriteAllText(module, content);
                File.SetLastWriteTimeUtc(module, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
                var artifact = new TaskItem(module);
                artifact.SetMetadata("Kind", "CoreModule");
                var task = new NetWasmWriteCompileArtifactManifestTask
                {
                    BuildEngine = new RecordingBuildEngine(),
                    FileDigestNotesPath = remembers ? Path.Combine(directory, "digests.json") : "",
                    InputAssemblyPath = module,
                    ArtifactManifestPath = Path.Combine(directory, "manifest.json"),
                    ProjectDirectory = directory,
                    Artifacts = [artifact],
                };
                Assert.True(task.Execute());
                return Assert.Single(task.ResolvedArtifacts).GetMetadata("Digest");
            }

            Assert.Equal(same, Digest("one") == Digest("two"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RejectsMissingCapabilities()
    {
        var requests = new RecordingManifestRequestBuilder();
        var builder = new RecordingManifestBuilder(EmptyResult());
        var writer = new RecordingManifestWriter();

        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteCompileArtifactManifestTask(null!, builder, writer, new Keeper()));
        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteCompileArtifactManifestTask(requests, null!, writer, new Keeper()));
        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteCompileArtifactManifestTask(requests, builder, null!, new Keeper()));
        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteCompileArtifactManifestTask(requests, builder, writer, null!));
    }

    private static NetWasmWriteCompileArtifactManifestTask CreateTask(
        ICompilerArtifactManifestTaskRequestBuilder requests,
        ICompilerArtifactManifestBuilder builder,
        ICompilerArtifactManifestWriter writer) => new(requests, builder, writer, new Keeper())
        {
            InputAssemblyPath = "application.dll",
            ArtifactManifestPath = "manifest.json",
            ProjectDirectory = ".",
        };

    private static CompilerArtifactManifestBuildResult EmptyResult() => new(
        new(1, "build", "profile", "wasm32", "none", "sdk", "compiler", "abi", "runtime", [], []),
        []);

    private sealed class RecordingManifestRequestBuilder : ICompilerArtifactManifestTaskRequestBuilder
    {
        public CompilerArtifactManifestTaskInput? Input { get; private set; }

        public CompilerArtifactManifestBuildRequest Build(CompilerArtifactManifestTaskInput input)
        {
            Input = input;
            return new(
                input.ManifestPath,
                input.ProjectDirectory,
                input.Profile,
                input.Target,
                input.FeatureSet,
                input.SdkVersion,
                input.CompilerVersion,
                input.RuntimeAbiVersion,
                input.RuntimeVersion,
                [],
                []);
        }
    }

    private sealed class RecordingManifestBuilder(CompilerArtifactManifestBuildResult result) :
        ICompilerArtifactManifestBuilder
    {
        public CompilerArtifactManifestBuildResult Build(CompilerArtifactManifestBuildRequest request) => result;
    }

    private sealed class ThrowingManifestBuilder : ICompilerArtifactManifestBuilder
    {
        public CompilerArtifactManifestBuildResult Build(CompilerArtifactManifestBuildRequest request) =>
            throw new InvalidOperationException("manifest failure");
    }

    private sealed class Keeper : IFileDigestKeeper
    {
        public void Keep()
        {
        }
    }

    private sealed class RecordingManifestWriter : ICompilerArtifactManifestWriter
    {
        public CompilerArtifactManifestWriteRequest? Request { get; private set; }

        public void Write(CompilerArtifactManifestWriteRequest request) => Request = request;
    }

    private sealed class RecordingBuildEngine : IBuildEngine
    {
        public List<BuildErrorEventArgs> Errors { get; } = [];
        public int ColumnNumberOfTaskNode => 0;
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => string.Empty;

        public bool BuildProjectFile(
            string projectFileName,
            string[] targetNames,
            System.Collections.IDictionary globalProperties,
            System.Collections.IDictionary targetOutputs) => false;

        public void LogCustomEvent(CustomBuildEventArgs e)
        {
        }

        public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e);

        public void LogMessageEvent(BuildMessageEventArgs e)
        {
        }

        public void LogWarningEvent(BuildWarningEventArgs e)
        {
        }
    }
}
