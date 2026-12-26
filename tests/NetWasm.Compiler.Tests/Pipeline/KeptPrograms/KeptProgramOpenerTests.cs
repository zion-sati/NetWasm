// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.KeptPrograms.KeptProgramFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class KeptProgramOpenerTests
{
    private static readonly ReachableProgram Program = Kept((Edited, ["text"]));
    private static readonly HostInteropModuleImport Module = new("module", "url", "caller");
    private static readonly UnitQueryIdentities Names = UnitQueryIdentities.Of([]);

    [Fact]
    public void AKeptProgramOpensWithWhatItsBodiesName()
    {
        var program = Open([new byte[] { 1 }], static () => Program);

        Assert.Same(Program.Methods, program!.Methods);
        Assert.Same(Names, program.KeptIdentities);
        // They grow as bodies are read.
        Assert.Same(CallSites, program.ManagedCallSites);
        Assert.Equal([Module], program.ModuleImports!.Imports);
        Assert.Equal(["wrapper"], program.ModuleImports.NamedByCallsOf);
    }

    [Fact]
    public void WhereNoneWasKeptThereIsNone()
    {
        Assert.Null(Open([], static () => throw new InvalidOperationException("something was read")));
        Assert.Null(Open([ReadOnlyMemory<byte>.Empty], static () => throw new InvalidOperationException("something was read")));
    }

    private object? CallSites { get; set; }

    private ReachableProgram? Open(ImmutableArray<ReadOnlyMemory<byte>> pieces, Func<ReachableProgram> read)
    {
        var kept = Requests.Kept(StageFixtures.Manifest with { ModuleImports = [Module] });
        kept = kept with { Facts = kept.Facts with { ModuleNamingMethods = ["wrapper"] }, Compile = kept.Compile with { Analyzed = Guid.NewGuid() } };
        var analyzer = StageFixtures.Silent<IKeptMethodAnalyzer>();
        return new KeptProgramOpener(
            EmissionFixtures.Fake<IUnitKeptProgramLoader>((_, arguments) =>
            {
                Assert.Equal([Requests.Request.Inputs.Directory, kept.Compile.Analyzed], arguments);
                return pieces;
            }),
            EmissionFixtures.Fake<IKeptMethodAnalyzerFactory>((_, arguments) =>
            {
                CallSites = arguments[1];
                return analyzer;
            }),
            new KeptProgramReaderFactory(),
            EmissionFixtures.Fake<IKeptProgramDeserializerFactory>((_, arguments) =>
            {
                Assert.Same(analyzer, arguments[0]);
                return EmissionFixtures.Fake<IKeptProgramDeserializer>((_, _) => read());
            }),
            EmissionFixtures.Fake<IKeptIdentityReader>((_, _) => Names)).Open(Requests.Request, kept, EditedMethodFixtures.Metadata());
    }
}
