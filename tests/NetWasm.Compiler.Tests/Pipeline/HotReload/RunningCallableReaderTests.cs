// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.Inputs.Definitions;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

using static EditedMethodFixtures;

public sealed class RunningCallableReaderTests
{
    private const int Lambda = 0x06000003;
    private static readonly MethodInstanceModel Kept = Method(0x06000001);
    private static readonly MethodInstanceModel Removed = Method(0x06000002);

    [Fact]
    public void TheMethodsOfDelegatesAreRead() =>
        Assert.Equal([Kept.CanonicalName], Read([Kept]).Methods!.Select(static method => method.CanonicalName));

    [Fact]
    public void AMethodOfALibraryStays()
    {
        var library = Kept with { Definition = Kept.Definition with { Key = new(new("Library"), 0x06000009) } };

        Assert.Single(Read([library]).Methods!);
    }

    [Fact]
    public void ALambdaAnEditRemovedIsLeftOut() => Assert.Single(Read([Kept, Method(Lambda)]).Methods!);

    [Fact]
    public void NothingIsKnownOfAnotherMethodAnEditRemoved() =>
        Assert.Equal("a method that a delegate may call is gone", Read([Kept, Removed]).Obstacle);

    [Fact]
    public void AMethodOfARemovedTypeGoesAsTheTypeDoes()
    {
        Assert.Empty(Read([Kept], _ => new List<CliTypeIdentity>()).Methods!);
        Assert.Equal("Unit is gone", Read([Kept], _ => CutoffFinding<IReadOnlyCollection<CliTypeIdentity>>.Blocked("Unit is gone")).Obstacle);
    }

    [Fact]
    public void NeedsItsInputsAndReader()
    {
        var reader = new RunningCallableReader(StageFixtures.Silent<IRunningTypeReader>());
        Assert.Throws<ArgumentNullException>("types", () => new RunningCallableReader(null!));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(null!, Request, Services));
        Assert.Throws<ArgumentNullException>("request", () => reader.Read(Program(), null!, Services));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(Program(), Request, null!));
    }

    private static ProgramMetadataServices Services => Metadata(methods: EmissionFixtures.Fake<IMethodRepository>((_, arguments) =>
        Kept.Definition with { Key = (EntityKey)arguments[0]! }));

    private static (IReadOnlyList<MethodInstanceModel>? Methods, string? Obstacle) Read(MethodInstanceModel[] callable,
        Func<ImmutableArray<CliTypeIdentity>, CutoffFinding<IReadOnlyCollection<CliTypeIdentity>>>? types = null)
    {
        var read = new RunningCallableReader(EmissionFixtures.Fake<IRunningTypeReader>((_, arguments) =>
                (types ?? (static found => new List<CliTypeIdentity>(found)))(((UnitProgramFacts)arguments[0]!).AllocatedTypes)))
            .Read(Program() with { CallableMethods = [.. callable.Select(UnitMethodInstanceCodec.Encode)] }, Request, Services);
        return read.Holds(out var methods, out var obstacle) ? (methods, null) : (null, obstacle);
    }

    // The C# compiler named the lambda; an assembly without detail has no definitions to tell.
    private static EarlyCutoffRequest Request { get; } = new(EmissionFixtures.Options with { HotReloadAssemblies = ["App"] },
        new MetadataCompilationSnapshot([], App, [], [Kept.Definition], []), null!, StageFixtures.Inputs with
        {
            Previous = new([new("Library", default, null), new("App", default, new(default, FrozenDictionary<int, InputFingerprint>.Empty)
            {
                Definitions = new Dictionary<DefinitionIdentity, KeptDefinition>
                {
                    [new(new(1, 1), 0)] = new(Lambda, "<Run>b__0", default),
                    [new(new(2, 2), 0)] = new(0x06000002, "Run", default),
                }.ToFrozenDictionary(),
            })]),
        });
}
