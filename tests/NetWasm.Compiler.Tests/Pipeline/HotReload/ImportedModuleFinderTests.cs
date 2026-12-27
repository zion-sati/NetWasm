// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class ImportedModuleFinderTests
{
    private static readonly HostInteropModuleImport First = Import("first"), Second = Import("second"), Third = Import("third");

    [Fact]
    public void NamesTheFirstModuleTheRunningAppLacks()
    {
        Assert.Equal("the edit imports the module 'second', which the running app does not have", Find([First], [Third, First, Second]));
        Assert.Equal("the edit imports the module 'first', which the running app does not have", Find([First], [First with { Url = "./other.js" }]));
    }

    // It is the module, not the call, that the app has; a name the program computes may be any the app has.
    [Fact]
    public void AModuleTheAppHasIsNoObstacle()
    {
        Assert.Null(Find([First, Second], [First with { Caller = "Other" }]));
        Assert.Null(Find([], [Import(null)]));
        Assert.Null(Find([First], []));
    }

    [Fact]
    public void RequiresItsArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new ImportedModuleFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new ImportedModuleFinder(new Modules([])).Find(null!));
    }

    private static HostInteropModuleImport Import(string? name) => new(name, "./module.js", "EntryPoint::Load");

    private static string? Find(ImmutableArray<HostInteropModuleImport> had, ImmutableArray<HostInteropModuleImport> has) =>
        new ImportedModuleFinder(new Modules(has)).Find(new(CompilationInputs.Empty, new([1], "running", new(), null!, []) { ModuleImports = had }, StageFixtures.Program));

    private sealed class Modules(ImmutableArray<HostInteropModuleImport> imports) : IJSHostModuleImportFinder
    {
        public JSHostModuleImports Find(ReachableProgram program)
        {
            Assert.Same(StageFixtures.Program, program);
            return new(imports, []);
        }
    }
}
