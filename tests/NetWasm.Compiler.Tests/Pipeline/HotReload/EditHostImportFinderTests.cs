// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class EditHostImportFinderTests
{
    private static readonly AssemblyIdentity CoreLib = new("NetWasm.CoreLib");
    private readonly EditHostImportFinder _finder = new();

    // CoreLib's of the console, clocks and random numbers, with what they wait with: those the world has. Of a program's own
    // imports and of files none.
    [Fact]
    public void WhatAnOrdinaryEditMayBeTheFirstToUseIsFound()
    {
        var print = Method(1, "wasi:cli/stdout@0.3.2", "write-via-stream");
        var stream = Method(2, "wasi:cli/stdout@0.3.2", "[stream-new-0]write-via-stream", builtIn: true);
        var wait = Method(3, "$root", "[waitable-set-new]", builtIn: true);
        var now = Method(4, "wasi:clocks/system-clock@0.3.2", "now");
        var metadata = Metadata(print, stream, wait, now,
            Method(5, "wasi:clocks/system-clock@0.3.2", "get-resolution"),
            Method(6, "wasi:clocks/monotonic-clock@0.3.2", "[async-lower]wait-for", builtIn: true),
            Method(10, "$root", "[backpressure-dec]", builtIn: true),
            Method(7, "wasi:filesystem/types@0.3.2", "read"),
            Method(8, "wasi:cli/stdout@0.3.2", "write-via-stream", assembly: "App"),
            new(new(CoreLib, 9), new(CoreLib, 100), "Ordinary", true, MethodSignatureModel.Create(CliValueKind.Void), 1));

        var found = _finder.Find(metadata, World(
            Function("wasi:cli/stdout@0.3.2", "write-via-stream"), Function("wasi:clocks/system-clock@0.3.2", "now"),
            Function("wasi:filesystem/types@0.3.2", "read"),
            Function("wasi:clocks/system-clock@0.3.2", "get-resolution") with { HasManagedBinding = false }));

        Assert.Equal([print.Key, stream.Key, wait.Key, now.Key], found);
    }

    [Fact]
    public void AWorldWithNoneOfThemGivesNone()
    {
        var metadata = Metadata(Method(1, "wasi:cli/stdout@0.3.2", "write-via-stream"), Method(2, "$root", "[waitable-set-new]", builtIn: true));

        Assert.Empty(_finder.Find(metadata, ComponentBoundaryContract.Empty));
        Assert.Empty(_finder.Find(metadata, World(Function("app:own/api", "read"))));
    }

    [Fact]
    public void NeedsTheProgramAndItsWorld()
    {
        Assert.Throws<ArgumentNullException>("metadata", () => _finder.Find(null!, ComponentBoundaryContract.Empty));
        Assert.Throws<ArgumentNullException>("world", () => _finder.Find(EmissionFixtures.Snapshot, null!));
    }

    private static MetadataCompilationSnapshot Metadata(params MethodDefinitionModel[] methods) => new([], new("App"), [], [.. methods], []);

    private static ComponentBoundaryContract World(params CanonicalAbiFunction[] imports) => new("app:own", "app", [.. imports], []);

    private static CanonicalAbiFunction Function(string interfaceName, string name) => new(interfaceName, name, default, [], null);

    private static MethodDefinitionModel Method(int token, string interfaceName, string name, bool builtIn = false, string assembly = "NetWasm.CoreLib") =>
        new(new(new(assembly), token), new(new(assembly), 100), name, true, MethodSignatureModel.Create(CliValueKind.Void), 0)
        {
            WitImport = new(interfaceName, name) { IsCanonicalBuiltIn = builtIn },
        };
}
