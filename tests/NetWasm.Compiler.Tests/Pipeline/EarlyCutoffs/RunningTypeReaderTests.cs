// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// App is edited and has the type Unit.
public sealed class RunningTypeReaderTests
{
    private static readonly CliTypeIdentity Unit = Named("Unit");
    private static readonly CliTypeIdentity Gone = Named("Outer+Gone");
    private static readonly CliTypeIdentity Closure = Named("Unit+<>c__DisplayClass1_0");
    private static readonly CliTypeIdentity Library = CliTypeIdentity.Named(new("Library"), "", "Box", false);

    [Fact]
    public void TheTypesTheProgramHasAreRead()
    {
        ImmutableArray<CliTypeIdentity> types =
            [Unit, Library, CliTypeIdentity.GenericInstantiation(Library, [Unit]), CliTypeIdentity.SzArray(Unit), CliTypeIdentity.Primitive("i4", CliValueKind.I4)];

        Assert.Equal(types, Read(types).Types!);
    }

    [Fact]
    public void AClosureAnEditRemovedIsLeftOut() => Assert.Equal([Unit],
        Read([Closure, Unit, CliTypeIdentity.SzArray(Closure), CliTypeIdentity.GenericInstantiation(Library, [Closure])]).Types!);

    [Fact]
    public void NothingIsKnownOfAnotherTypeAnEditRemoved()
    {
        Assert.Equal("[App]Unit+<Items>d__1 is gone", Read([Named("Unit+<Items>d__1")]).Obstacle);
        Assert.Equal("[App]<>f__AnonymousType0`1 is gone", Read([CliTypeIdentity.GenericInstantiation(Named("<>f__AnonymousType0`1"), [Unit])]).Obstacle);
        Assert.Equal("[App]Outer+Gone is gone", Read([Unit, Gone]).Obstacle);
        Assert.Equal("[App]Outer+Gone is gone", Read([CliTypeIdentity.GenericInstantiation(Gone, [Unit])]).Obstacle);
        Assert.Equal("[App]Outer+Gone is gone", Read([CliTypeIdentity.GenericInstantiation(Library, [CliTypeIdentity.SzArray(Gone)])]).Obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("removed", () => new RunningTypeReader(null!, new LambdaClassClassifier()));
        Assert.Throws<ArgumentNullException>("lambdas", () => new RunningTypeReader(new RemovedTypeFinderFactory(), null!));
        Assert.Throws<ArgumentNullException>("program", () => new RunningTypeReader(new RemovedTypeFinderFactory(), new LambdaClassClassifier()).Read(null!, Request));
        Assert.Throws<ArgumentNullException>("request", () => new RunningTypeReader(new RemovedTypeFinderFactory(), new LambdaClassClassifier()).Read(Program(), null!));
    }

    private static (IReadOnlyCollection<CliTypeIdentity>? Types, string? Obstacle) Read(ImmutableArray<CliTypeIdentity> allocated)
    {
        new RunningTypeReader(new RemovedTypeFinderFactory(), new LambdaClassClassifier()).Read(Program() with { AllocatedTypes = allocated }, Request).Holds(out var types, out var obstacle);
        return (types, obstacle);
    }

    private static EarlyCutoffRequest Request { get; } = new(EmissionFixtures.Options with { HotReloadAssemblies = ["App"] },
        new MetadataCompilationSnapshot([], App, [new(new EntityKey(App, 0x02000001), "", "Unit", false, [], [])], [], []), null!, null!);

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(App, "", name, false);
}
