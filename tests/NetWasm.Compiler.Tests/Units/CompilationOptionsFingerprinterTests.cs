// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Units;

// The early cutoff serves a compile only from one with the same options: every option that
// can change the module changes the fingerprint, and a WIT file is taken by its content.
public sealed class CompilationOptionsFingerprinterTests
{
    private static readonly CompilerOptions Base = new("app.dll", ["corelib.dll"], "EntryPoint", "Run", []);

    public static TheoryData<string> Changes => new()
    {
        "export", "entry token", "diagnostic trace", "world", "source", "alias", "import module", "stack trace",
        "feature switch", "runtime property", "native library", "collector with generations",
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
            "source" => Base with { SourcePaths = ["Program.cs"] },
            "alias" => Base with { ReferenceAssemblyAliases = ImmutableDictionary<string, string>.Empty.Add("System.Runtime", "NetWasm.CoreLib") },
            "import module" => Base with { ImportModules = ["host"] },
            "feature switch" => Base with { FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("Feature", true) },
            "runtime property" => Base with { RuntimeProperties = [("Name", "Value")] },
            "collector with generations" => Base with { Collector = RuntimeCollector.NetWasmGen },
            "native library" => Base with { LinkedNativeLibraries = ["libz"] },
            _ => Base with { EmitStackTrace = true },
        };

        Assert.NotEqual(Of(Base), Of(changed));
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
