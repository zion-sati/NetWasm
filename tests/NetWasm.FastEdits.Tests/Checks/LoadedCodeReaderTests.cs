// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.FastEdits.Checks;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Hosting;

namespace NetWasm.FastEdits.Tests.Checks;

public sealed class LoadedCodeReaderTests : IDisposable
{
    private readonly TestFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    // Each has its own name, since this process keeps what other tests load.
    private string Library() => _folder.WriteLibrary($"L{Guid.NewGuid():N}.dll", "public class Shared { }");

    // As the program itself puts it together for this system.
    private static LoadedCodeReader Reader() => Reader(HostComposition.NativeModules().Read());

    private static LoadedCodeReader Reader(ImmutableArray<string> modules) => new(new Modules(modules), new ArtifactPathResolver(), Environment.ProcessPath!);

    private sealed class Modules(ImmutableArray<string> all) : INativeModuleReader
    {
        public ImmutableArray<string> Read() => all;
    }

    [Fact]
    public void AnAssemblyHasItsFile()
    {
        var file = Library();
        new AssemblyLoadContext("test").LoadFromAssemblyPath(file);

        var loaded = Reader().Read();

        Assert.Contains(file, loaded.Assemblies);
        Assert.Contains(typeof(object).Assembly.Location, loaded.Assemblies);
    }

    [Fact]
    public void OneFromBytesIsUnknownUnlessThisProgramFoundIt()
    {
        var (own, foreign, inside) = (Library(), Library(), Library());
        var context = new AnalyzerLoadContext(_folder.Root, _folder.Root + "/none", new AnalyzerFileFinder([own, Path.Combine(_folder.Root, "gone.dll")]));
        // One that it cannot load is none.
        Assert.Throws<FileNotFoundException>(() => context.LoadFromAssemblyName(new("gone")));
        var name = AssemblyName.GetAssemblyName(own);
        Assert.Empty(context.LoadFromAssemblyName(name).Location);
        var others = new[] { Assembly.Load(File.ReadAllBytes(foreign)), context.LoadFromStream(new MemoryStream(File.ReadAllBytes(inside))) };

        var unknown = Reader().Read().Unknown;

        Assert.DoesNotContain(name.FullName, unknown);
        Assert.All(others, other => Assert.Contains(other.FullName, unknown));
    }

    [Fact]
    public void ANativeLibraryIsAModule()
    {
        var original = Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), OperatingSystem.IsMacOS() ? "libSystem.IO.Compression.Native.dylib" : OperatingSystem.IsWindows() ? "System.IO.Compression.Native.dll" : "libSystem.IO.Compression.Native.so");
        var copy = Path.Combine(_folder.Root, "native" + Path.GetExtension(original));
        File.Copy(original, copy);
        var library = NativeLibrary.Load(copy);
        try
        {
            Assert.Contains(Reader().Read().Modules, module => module.EndsWith(Path.GetFileName(_folder.Root) + Path.DirectorySeparatorChar + Path.GetFileName(copy), StringComparison.Ordinal));
        }
        finally
        {
            NativeLibrary.Free(library);
        }
    }

    // The C# compiler's translated messages are not among the files that a build names.
    [Fact]
    public void TranslatedTextsAreNoCode()
    {
        var texts = typeof(Microsoft.CodeAnalysis.Compilation).Assembly.GetSatelliteAssembly(new("de"));
        Assert.True(File.Exists(texts.Location));

        var loaded = Reader().Read();

        Assert.DoesNotContain(texts.Location, loaded.Assemblies);
        Assert.DoesNotContain(texts.Location, loaded.Modules);
    }

    // Else every process would refuse its edits.
    [Fact]
    public void WhatIsNoFileIsLeftOut() => Assert.All(Reader().Read().Modules, static module => Assert.False(module.StartsWith("/dev/", StringComparison.Ordinal) || module.StartsWith("/memfd:", StringComparison.Ordinal), module));

    // Then nobody would notice one.
    [Fact]
    public void WithoutAListOfTheModulesThereAreNoEdits()
    {
        Assert.Throws<NoFastEditsException>(() => Reader([]).Read());
        Assert.Throws<NoFastEditsException>(() => Reader([Library()]).Read());
        Assert.Throws<NoFastEditsException>(() => Reader([Environment.ProcessPath + ".gone"]).Read());
    }

    [Fact]
    public void AModuleWithoutAFileIsLeftOut() => Assert.Equal([Environment.ProcessPath!], Reader([Environment.ProcessPath!, "/usr/lib/libobjc.A.dylib.gone"]).Read().Modules);

    [Fact]
    public void TheProgramMayBeNamedByALink()
    {
        var link = Path.Combine(_folder.Root, "program");
        File.CreateSymbolicLink(link, Environment.ProcessPath!);

        Assert.Equal([link], Reader([link]).Read().Modules);
    }
}
