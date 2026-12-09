// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Utilities;
using Mono.Cecil;
using NetWasm.Sdk.Pack.References;
using Xunit;

namespace NetWasm.Sdk.Pack.Tests;

public sealed class GenerateFrameworkReferenceViewsTaskTests
{
    [Fact]
    public void PreservesOriginalAndMetadataWhileRegeneratingChangedViews()
    {
        using var directory = new PackTestFixtures.TemporaryDirectory();
        var input = WriteAssembly(directory.Path, "Backport");
        var platform = WriteAssembly(directory.Path, "Platform");
        var original = File.ReadAllBytes(input);
        var item = new TaskItem(input);
        item.SetMetadata("NuGetPackageId", "Backport");
        item.SetMetadata("Aliases", "global");
        var builder = new RecordingBuilder();
        var task = new GenerateFrameworkReferenceViewsTask(new Selecting(), builder)
        {
            References = [item],
            PlatformPath = platform,
            OutputDirectory = Path.Combine(directory.Path, "views"),
            BuildEngine = new PackTestFixtures.RecordingBuildEngine()
        };
        Assert.True(task.Execute());
        var view = Assert.Single(task.Views);
        Assert.Equal(input, view.GetMetadata("NetWasmOriginalReference"));
        Assert.Equal("true", view.GetMetadata("NetWasmMetadataReference"));
        Assert.Equal("Backport", view.GetMetadata("NuGetPackageId"));
        Assert.Equal("global", view.GetMetadata("Aliases"));
        Assert.Equal(original, builder.Request!.Implementation);
        Assert.Equal(File.ReadAllBytes(platform), builder.Request.Platform);
        Assert.Equal(original, File.ReadAllBytes(input));
        File.SetLastWriteTimeUtc(view.ItemSpec, new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var timestamp = File.GetLastWriteTimeUtc(view.ItemSpec);
        Assert.True(task.Execute());
        Assert.Equal(timestamp, File.GetLastWriteTimeUtc(view.ItemSpec));
        builder.Image = [2];
        WriteAssembly(directory.Path, "Backport", new Version(2, 0));
        var changed = File.ReadAllBytes(input);
        Assert.True(task.Execute());
        Assert.Equal(view.ItemSpec, Assert.Single(task.Views).ItemSpec);
        Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(view.ItemSpec));
        Assert.Equal(changed, File.ReadAllBytes(input));
    }

    // A build whose references and platform hold the bytes they held parses no assembly again:
    // the views and the references without one are the last invocation's. The stamps are the
    // files' contents, never their times.
    [Fact]
    public void UnchangedReferencesAreAnsweredFromTheLastInvocation()
    {
        using var directory = new PackTestFixtures.TemporaryDirectory();
        var input = WriteAssembly(directory.Path, "Backport");
        var unrelated = WriteAssembly(directory.Path, "Unrelated");
        var platform = WriteAssembly(directory.Path, "Platform");
        var selector = new SelectingOnly("Backport");
        var builder = new RecordingBuilder();
        var task = new GenerateFrameworkReferenceViewsTask(selector, builder)
        {
            References = [Reference(input, "Backport"), Reference(unrelated, "Unrelated")],
            PlatformPath = platform,
            OutputDirectory = Path.Combine(directory.Path, "views"),
            BuildEngine = new PackTestFixtures.RecordingBuildEngine()
        };
        Assert.True(task.Execute());
        var view = Assert.Single(task.Views);
        Assert.Equal(2, selector.Asked);

        Assert.True(task.Execute());
        Assert.Equal(view.ItemSpec, Assert.Single(task.Views).ItemSpec);
        Assert.Equal(input, task.Views[0].GetMetadata("NetWasmOriginalReference"));
        Assert.Equal("Backport", task.Views[0].GetMetadata("NuGetPackageId"));
        Assert.Equal(2, selector.Asked);

        // A file touched but not changed keeps its answer.
        File.SetLastWriteTimeUtc(unrelated, File.GetLastWriteTimeUtc(unrelated).AddHours(1));
        Assert.True(task.Execute());
        Assert.Equal(2, selector.Asked);

        // A reference replaced in place with its time kept, a changed platform, a deleted view and
        // a view whose bytes changed are each answered anew.
        var time = File.GetLastWriteTimeUtc(unrelated);
        WriteAssembly(directory.Path, "Unrelated", new Version(2, 0));
        File.SetLastWriteTimeUtc(unrelated, time);
        Assert.True(task.Execute());
        Assert.Equal(3, selector.Asked);
        WriteAssembly(directory.Path, "Platform", new Version(2, 0));
        Assert.True(task.Execute());
        Assert.Equal(5, selector.Asked);
        File.Delete(view.ItemSpec);
        Assert.True(task.Execute());
        Assert.Equal(6, selector.Asked);
        Assert.True(File.Exists(view.ItemSpec));
        File.WriteAllBytes(view.ItemSpec, [7]);
        Assert.True(task.Execute());
        Assert.Equal(7, selector.Asked);
        Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(view.ItemSpec));
    }

    // The stamps are only a cache: a damaged or unreadable file is answered without, never an error.
    [Theory]
    [InlineData("")]
    [InlineData("not a header\n")]
    [InlineData("partial line without its end")]
    public void DamagedStampsAreAnsweredAnew(string content)
    {
        using var directory = new PackTestFixtures.TemporaryDirectory();
        var input = WriteAssembly(directory.Path, "Backport");
        var platform = WriteAssembly(directory.Path, "Platform");
        var selector = new SelectingOnly("Backport");
        var task = new GenerateFrameworkReferenceViewsTask(selector, new RecordingBuilder())
        {
            References = [Reference(input, "Backport")],
            PlatformPath = platform,
            OutputDirectory = Path.Combine(directory.Path, "views"),
            BuildEngine = new PackTestFixtures.RecordingBuildEngine()
        };
        Assert.True(task.Execute());
        var stamps = Path.Combine(task.OutputDirectory, "views.stamps");
        var whole = File.ReadAllText(stamps);
        File.WriteAllText(stamps, content.Length == 0 ? whole[..^1] : content);
        Assert.True(task.Execute());
        Assert.Equal(2, selector.Asked);
        Assert.Single(task.Views);
        Assert.Equal(whole, File.ReadAllText(stamps));

        using (new FileStream(stamps, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.True(task.Execute());
        Assert.Single(task.Views);
        Assert.Equal(3, selector.Asked);
    }

    private static TaskItem Reference(string path, string packageId)
    {
        var item = new TaskItem(path);
        item.SetMetadata("NuGetPackageId", packageId);
        return item;
    }

    private sealed class SelectingOnly(string packageId) : IFrameworkReferenceTypeSelector
    {
        public int Asked { get; private set; }

        public IReadOnlyList<string> SelectTypes(FrameworkReferenceSelection request)
        {
            Asked++;
            return request.PackageId == packageId ? ["System.Shared"] : [];
        }
    }

    [Fact]
    public void UnselectedAndNonPackageReferencesProduceNoView()
    {
        using var directory = new PackTestFixtures.TemporaryDirectory();
        var input = WriteAssembly(directory.Path, "Unrelated");
        var item = new TaskItem(input);
        item.SetMetadata("NuGetPackageId", "Unrelated");
        var builder = new RecordingBuilder();
        var task = new GenerateFrameworkReferenceViewsTask(new FrameworkReferenceTypeSelector(), builder)
        {
            References = [item, new TaskItem(Path.Combine(directory.Path, "not-read.dll"))],
            PlatformPath = input,
            OutputDirectory = Path.Combine(directory.Path, "views"),
            BuildEngine = new PackTestFixtures.RecordingBuildEngine()
        };
        Assert.True(task.Execute());
        Assert.Empty(task.Views);
        Assert.Null(builder.Request);
        Assert.Equal(["views.stamps"], Directory.GetFileSystemEntries(task.OutputDirectory).Select(Path.GetFileName));
    }

    [Fact]
    public void FailedInvocationClearsPriorOutputItems()
    {
        using var directory = new PackTestFixtures.TemporaryDirectory();
        var input = WriteAssembly(directory.Path, "Backport");
        var item = new TaskItem(input);
        item.SetMetadata("NuGetPackageId", "Backport");
        var task = new GenerateFrameworkReferenceViewsTask(new Selecting(), new RecordingBuilder())
        {
            References = [item],
            PlatformPath = input,
            OutputDirectory = Path.Combine(directory.Path, "views"),
            BuildEngine = new PackTestFixtures.RecordingBuildEngine()
        };
        Assert.True(task.Execute());
        Assert.Single(task.Views);
        task.PlatformPath = Path.Combine(directory.Path, "missing.dll");
        Assert.False(task.Execute());
        Assert.Empty(task.Views);
    }

    private static string WriteAssembly(string directory, string name, Version? version = null)
    {
        using var assembly = AssemblyDefinition.CreateAssembly(new(name, version ?? new Version(1, 0)), name, ModuleKind.Dll);
        var path = Path.Combine(directory, name + ".dll");
        assembly.Write(path);
        return path;
    }

    private sealed class Selecting : IFrameworkReferenceTypeSelector
    {
        public IReadOnlyList<string> SelectTypes(FrameworkReferenceSelection request) => ["System.Shared"];
    }

    private sealed class RecordingBuilder : IFrameworkReferenceViewBuilder
    {
        public FrameworkReferenceViewRequest? Request { get; private set; }
        public byte[] Image { get; set; } = [1];
        public byte[] Build(FrameworkReferenceViewRequest request)
        {
            Request = request;
            return Image;
        }
    }
}
