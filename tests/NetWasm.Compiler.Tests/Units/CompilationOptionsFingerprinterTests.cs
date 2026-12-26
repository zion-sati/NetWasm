// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Units;

// The early cutoff serves a compile only from one with the same options: every option that
// can change the module changes the fingerprint, and a WIT file is taken by its content.
public sealed class CompilationOptionsFingerprinterTests
{
    private static readonly CompilerOptions Base = new("app.dll", ["corelib.dll"], "EntryPoint", "Run", []);
    private static readonly CallReplacement Replacement = new(
        new("app", Guid.NewGuid(), 0x06000001), 5, new("other", Guid.NewGuid(), 0x06000002));

    public static TheoryData<string> Changes => new()
    {
        "export", "entry token", "diagnostic trace", "world", "alias", "import module", "stack trace",
        "feature switch", "runtime property", "native library", "collector with generations", "call replacement", "hot-reload assembly", "reference",
        "host files",
    };

    [Fact]
    public void EqualOptionsHaveOneFingerprint()
    {
        Assert.Equal(Of(Base), Of(Base with { }));
        Assert.Throws<ArgumentNullException>(() => Of(null!));
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public void EveryOptionThatShapesTheModuleChangesTheFingerprint(string change)
    {
        var changed = change switch
        {
            "export" => Base with { Exports = [new RequestedExport("run", "EntryPoint", "Run")] },
            "entry token" => Base with { EntryMethodToken = 0x06000001 },
            "diagnostic trace" => Base with { DiagnosticTracePath = "trace.json" },
            "world" => Base with { WitWorld = "app" },
            "alias" => Base with { ReferenceAssemblyAliases = ImmutableDictionary<string, string>.Empty.Add("System.Runtime", "NetWasm.CoreLib") },
            "import module" => Base with { ImportModules = ["host"] },
            "feature switch" => Base with { FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("Feature", true) },
            "runtime property" => Base with { RuntimeProperties = [("Name", "Value")] },
            "collector with generations" => Base with { Collector = RuntimeCollector.NetWasmGen },
            "call replacement" => Base with { CallReplacements = [Replacement] },
            "hot-reload assembly" => Base with { HotReloadAssemblies = ["app"] },
            "reference" => Base with { ReferencePaths = ["corelib.dll", "library.dll"] },
            "host files" => Base with { HostFilesAnswerAtOnce = true },
            "native library" => Base with { LinkedNativeLibraries = ["libz"] },
            _ => Base with { EmitStackTrace = true },
        };

        Assert.NotEqual(Of(Base), Of(changed));
    }

    // A new class usually comes in a new file: the module shows the class, and nothing in it reads the list.
    [Fact]
    public void TheListOfSourceFilesIsNoOption()
    {
        Assert.Equal(Of(Base), Of(Base with { SourcePaths = ["Program.cs"] }));
        Assert.Equal(Of(Base with { SourcePaths = ["Program.cs"] }), Of(Base with { SourcePaths = ["Program.cs", "Added.cs"] }));
    }

    // An edit may move the entry point's row, which KeptCompilationReader compares by what the last compile knew it as.
    [Fact]
    public void AHotReloadBuildsEntryRowIsNoOption()
    {
        var reloading = Base with { HotReloadAssemblies = ["app"] };

        Assert.Equal(Of(reloading with { EntryMethodToken = 0x06000001 }), Of(reloading with { EntryMethodToken = 0x06000002 }));
    }

    // An edit may be the first to use a library; the comparison of the assemblies sees the rest (RunningProgramReader).
    [Fact]
    public void AHotReloadBuildsReferencesAreNoOption()
    {
        var reloading = Base with { HotReloadAssemblies = ["app"] };

        Assert.Equal(Of(reloading), Of(reloading with { ReferencePaths = ["corelib.dll", "library.dll"] }));
    }

    // A replaced call is taken by its place and the exact builds of both assemblies.
    [Fact]
    public void ACallReplacementIsTakenWhole()
    {
        var first = Of(Base with { CallReplacements = [Replacement] });

        Assert.Equal(first, Of(Base with { CallReplacements = [Replacement with { }] }));
        Assert.NotEqual(first, Of(Base with { CallReplacements = [Replacement with { IlOffset = 6 }] }));
        Assert.NotEqual(first, Of(Base with { CallReplacements = [Replacement with { Caller = Replacement.Caller with { ModuleVersion = Guid.NewGuid() } }] }));
        Assert.NotEqual(first, Of(Base with { CallReplacements = [Replacement with { Target = Replacement.Target with { MetadataToken = 0x06000003 } }] }));
        Assert.Equal(Of(Base), Of(Base with { CallReplacements = default }));
    }

    // Verification alone changes no module, but a verified hot-reload build takes over none that edits have added to.
    [Fact]
    public void VerificationTellsHotReloadBuildsApart()
    {
        var reloading = Base with { HotReloadAssemblies = ["app"] };

        Assert.Equal(Of(Base), Of(Base with { VerifyCompiledUnits = true }));
        Assert.NotEqual(Of(reloading), Of(reloading with { VerifyCompiledUnits = true }));
    }

    // An archive gives a variadic function's stubs their type, so it is taken by its size and time: missing, present
    // and changed each fingerprint apart. Archives never set fingerprint as none.
    [Fact]
    public void ANativeArchiveIsTakenByItsSizeAndTime()
    {
        var archive = Path.Combine(Path.GetTempPath(), "netwasm-fingerprint-" + Guid.NewGuid().ToString("N") + ".a");
        try
        {
            var options = Base with { NativeArchives = [("sqlite3", archive)] };
            var missing = Of(options);
            File.WriteAllBytes(archive, [1]);
            var first = Of(options);
            File.WriteAllBytes(archive, [1, 2]);

            Assert.NotEqual(missing, first);
            Assert.NotEqual(first, Of(options));
            Assert.Equal(Of(Base), Of(Base with { NativeArchives = default }));
        }
        finally
        {
            File.Delete(archive);
        }
    }

    [Fact]
    public void AWitFileIsTakenByItsContent()
    {
        var wit = Path.Combine(Path.GetTempPath(), "netwasm-fingerprint-" + Guid.NewGuid().ToString("N") + ".wit");
        try
        {
            var options = Base with { WitPath = wit };
            var missing = Of(options);
            File.WriteAllText(wit, "package app:one;");
            var first = Of(options);
            File.WriteAllText(wit, "package app:two;");

            Assert.NotEqual(missing, first);
            Assert.NotEqual(first, Of(options));
        }
        finally
        {
            File.Delete(wit);
        }
    }

    private static string Of(CompilerOptions options) => new CompilationOptionsFingerprinter().Fingerprint(options);
}
