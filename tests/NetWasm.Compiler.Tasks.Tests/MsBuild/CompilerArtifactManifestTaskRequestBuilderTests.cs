// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

public sealed class CompilerArtifactManifestTaskRequestBuilderTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MetadataViewsRemainDistinctHashInputs(bool alsoInReferenceList)
    {
        var view = new TaskItem("contract-view.dll");
        var input = new CompilerArtifactManifestTaskInput(
            "manifest.json", ".", "netwasm0.1", "wasm32", "none",
            "sdk", "compiler", "abi", "runtime", "app.dll",
            alsoInReferenceList ? [new TaskItem("library.dll"), view] : [new TaskItem("library.dll")],
            [], null, [], MetadataReferences: [view]);

        var request = new CompilerArtifactManifestTaskRequestBuilder(new ArtifactPathResolver()).Build(input);

        Assert.Equal(["InputAssembly", "Reference", "MetadataReference"],
            request.Inputs.Select(item => item.Kind));
        Assert.Equal("contract-view.dll", request.Inputs[2].Path);
    }

    [Fact]
    public void BuilderMapsInputsAndArtifactMetadata()
    {
        var artifact = new TaskItem("application.core.wasm");
        artifact.SetMetadata("Kind", "CoreModule");
        artifact.SetMetadata("MediaType", "application/wasm");
        artifact.SetMetadata("CopyToPublishDirectory", "Never");
        var input = new CompilerArtifactManifestTaskInput(
            "obj/manifest.json",
            "/project",
            "netwasm0.1",
            "wasm64",
            "simd",
            "sdk",
            "compiler",
            "abi",
            "runtime",
            "bin/application.dll",
            [new TaskItem("bin/reference.dll")],
            [new TaskItem("Program.cs")],
            "runtime/runtime-abi.json",
            [artifact]);

        var request = new CompilerArtifactManifestTaskRequestBuilder(new ArtifactPathResolver()).Build(input);

        Assert.Equal("obj/manifest.json", request.ManifestPath);
        Assert.Equal("/project", request.ProjectDirectory);
        Assert.Equal(["InputAssembly", "Reference", "Source", "RuntimeAbiManifest"], request.Inputs.Select(static item => item.Kind));
        Assert.Equal("bin/application.dll", request.Inputs[0].Path);
        var output = Assert.Single(request.Outputs);
        Assert.Equal("CoreModule", output.Kind);
        Assert.Equal("application/wasm", output.MediaType);
        Assert.Equal("application.core.wasm", output.Path);
        Assert.Equal("Never", output.CopyToPublishDirectory);
    }

    [Fact]
    public void BuilderRecordsCompilationSettingsAndTheSelectedWitClosure()
    {
        var input = new CompilerArtifactManifestTaskInput(
            "manifest.json", ".", "netwasm0.1", "wasm32", "none",
            "sdk", "compiler", "abi", "runtime", "worker.dll", [], [], null, [],
            CompilationIdentityPath: "obj/compilation.identity",
            WitInputs: [new TaskItem("worker/world.wit"), new TaskItem("worker/deps/platform.wit")]);
        var builder = Assert.IsAssignableFrom<ICompilerArtifactManifestTaskRequestBuilder>(
            new CompilerArtifactManifestTaskRequestBuilder(new ArtifactPathResolver()));

        var request = builder.Build(input);

        Assert.Equal(["InputAssembly", "CompilationIdentity", "Wit", "Wit"],
            request.Inputs.Select(item => item.Kind));
        Assert.Equal(["worker.dll", "obj/compilation.identity", "worker/world.wit",
            "worker/deps/platform.wit"], request.Inputs.Select(item => item.Path));
    }

    [Fact]
    public void BuilderUsesStableMetadataDefaults()
    {
        var input = new CompilerArtifactManifestTaskInput(
            "manifest.json",
            ".",
            "profile",
            "wasm32",
            "none",
            "sdk",
            "compiler",
            "abi",
            "runtime",
            "app.dll",
            [],
            [],
            null,
            [new TaskItem("app.wasm")]);

        var request = new CompilerArtifactManifestTaskRequestBuilder(new ArtifactPathResolver()).Build(input);

        var output = Assert.Single(request.Outputs);
        Assert.Equal("Unknown", output.Kind);
        Assert.Equal("application/octet-stream", output.MediaType);
        Assert.Equal("PreserveNewest", output.CopyToPublishDirectory);
    }

    [Theory]
    [InlineData("obj")]
    [InlineData("obj/")]
    public void BuilderResolvesSourceItemsWhenFullPathMetadataIsAbsent(string generatedRoot)
    {
        var input = new CompilerArtifactManifestTaskInput(
            "manifest.json", ".", "profile", "wasm32", "none", "sdk", "compiler",
            "abi", "runtime", "app.dll", [],
            [new ItemWithoutFullPath("Program.cs"), new ItemWithoutFullPath("obj/generated.cs")],
            null, [], generatedRoot, WitInputs: []);
        var builder = Assert.IsAssignableFrom<ICompilerArtifactManifestTaskRequestBuilder>(
            new CompilerArtifactManifestTaskRequestBuilder(new ArtifactPathResolver()));

        var result = builder.Build(input);

        var source = Assert.Single(result.Inputs, item => item.Kind == "Source");
        Assert.Equal("Program.cs", source.Path);
    }

    [Fact]
    public void BuilderExcludesGeneratedCompileItemsFromNoBuildFreshness()
    {
        var authored = new TaskItem("Program.cs");
        var autoGenerated = new TaskItem("generated/Application.AssemblyInfo.cs");
        autoGenerated.SetMetadata("AutoGen", "true");
        var generatedUnderRoot = new TaskItem("obj/TargetFrameworkAttributes.cs");
        var input = new CompilerArtifactManifestTaskInput(
            "manifest.json",
            ".",
            "profile",
            "wasm32",
            "none",
            "sdk",
            "compiler",
            "abi",
            "runtime",
            "app.dll",
            [],
            [authored, autoGenerated, generatedUnderRoot],
            null,
            [],
            "obj");

        var request = new CompilerArtifactManifestTaskRequestBuilder(new ArtifactPathResolver()).Build(input);

        var source = Assert.Single(request.Inputs, static item => item.Kind == "Source");
        Assert.Equal("Program.cs", source.Path);
    }
    // A generated source named by its real path stays generated when the project is named through
    // a symbolic link, as MSBuild and the operating system can name them in one build.
    [Fact]
    public void BuilderExcludesGeneratedSourcesWhenTheProjectIsNamedThroughALink()
    {
        var root = Path.Combine(Path.GetTempPath(), $"netwasm-generated-{Guid.NewGuid():N}");
        var project = Directory.CreateDirectory(Path.Combine(root, "project")).FullName;
        Directory.CreateDirectory(Path.Combine(project, "obj"));
        var link = Path.Combine(root, "link");
        try
        {
            try
            {
                Directory.CreateSymbolicLink(link, project);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
            {
                Assert.Skip($"Symbolic links are not available here: {exception.Message}");
            }

            var input = new CompilerArtifactManifestTaskInput(
                "manifest.json", link, "profile", "wasm32", "none", "sdk", "compiler",
                "abi", "runtime", "app.dll", [],
                [new TaskItem(Path.Combine(link, "Program.cs")), new TaskItem(Path.Combine(project, "obj", "Attributes.cs"))],
                null, [], "obj", WitInputs: []);

            var request = new CompilerArtifactManifestTaskRequestBuilder(new ArtifactPathResolver()).Build(input);

            var source = Assert.Single(request.Inputs, static item => item.Kind == "Source");
            Assert.Equal(Path.Combine(link, "Program.cs"), source.Path);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class ItemWithoutFullPath(string path) : ITaskItem
    {
        private readonly TaskItem _item = new(path);
        public string ItemSpec { get => _item.ItemSpec; set => _item.ItemSpec = value; }
        public int MetadataCount => _item.MetadataCount;
        public ICollection MetadataNames => _item.MetadataNames;
        public string GetMetadata(string metadataName) => metadataName == "FullPath"
            ? string.Empty
            : _item.GetMetadata(metadataName);
        public void SetMetadata(string metadataName, string metadataValue) =>
            _item.SetMetadata(metadataName, metadataValue);
        public void RemoveMetadata(string metadataName) => _item.RemoveMetadata(metadataName);
        public void CopyMetadataTo(ITaskItem destinationItem) => _item.CopyMetadataTo(destinationItem);
        public IDictionary CloneCustomMetadata() => _item.CloneCustomMetadata();
    }

}
