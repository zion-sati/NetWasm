// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Units;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class HeldTypeQueryObstacleFinderTests : IDisposable
{
    private readonly LoadedFields _program = new("""
        using System;
        public class Held
        {
            private readonly Type _shown = typeof(Held);
            private Type _any = typeof(Held);
            public bool Declared() => Attribute.IsDefined(_shown, typeof(ObsoleteAttribute), false);
            public object[] Own() => _shown.GetCustomAttributes(false);
            public bool Any() => Attribute.IsDefined(_any, typeof(ObsoleteAttribute), false);
            public bool Known() => Attribute.IsDefined(typeof(Held), typeof(ObsoleteAttribute), false);
            public Type Shown() => _shown;
            public string Name() => _shown.Name;
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public extern bool Written();
        }
        """);

    public void Dispose() => _program.Dispose();

    [Theory]
    [InlineData("Declared")]
    [InlineData("Own")]
    public void AQueryForTheAttributesOfTheTypeInAFieldIsAnObstacle(string asking) => Assert.Equal(
        $"{Instance(asking).CanonicalName} asks for the attributes of the type in a field, which only a full compile answers", Find("Name", asking));

    [Fact]
    public void OtherQueriesAndOtherUsesOfTheFieldAreNone() => Assert.Null(Find("Any", "Known", "Shown", "Name", "Written"));

    // Such a build compares what each method adds with what it added.
    [Fact]
    public void ABuildThatTakesNoEditsHasNone() => Assert.Null(Finder().Find(Edited([EditedMethodFixtures.Analysis(Instance("Declared"))]), Request(), _program.Services));

    [Fact]
    public void NeedsItsInputs()
    {
        var (bodies, instances, calls) = (_program.Service<IMethodBodyReaderFactory>(), _program.Service<IMethodInstanceResolverFactory>(), new CalledMethodResolverFactory());
        Assert.Throws<ArgumentNullException>("bodies", () => new HeldTypeQueryObstacleFinder(null!, instances, calls, new HeldTypeFieldClassifier()));
        Assert.Throws<ArgumentNullException>("instances", () => new HeldTypeQueryObstacleFinder(bodies, null!, calls, new HeldTypeFieldClassifier()));
        Assert.Throws<ArgumentNullException>("calls", () => new HeldTypeQueryObstacleFinder(bodies, instances, null!, new HeldTypeFieldClassifier()));
        Assert.Throws<ArgumentNullException>("held", () => new HeldTypeQueryObstacleFinder(bodies, instances, calls, null!));
        Assert.Throws<ArgumentNullException>("analyzed", () => Finder().Find(null!, Request(), _program.Services));
        Assert.Throws<ArgumentNullException>("request", () => Finder().Find(Edited(), null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => Finder().Find(Edited(), Request(), null!));
    }

    private string? Find(params string[] edited) =>
        Finder().Find(Edited([.. edited.Select(name => EditedMethodFixtures.Analysis(Instance(name)))]), Request(new InputFingerprint(1, 2)), _program.Services);

    private HeldTypeQueryObstacleFinder Finder() =>
        new(_program.Service<IMethodBodyReaderFactory>(), _program.Service<IMethodInstanceResolverFactory>(), new CalledMethodResolverFactory(), new HeldTypeFieldClassifier());

    private EarlyCutoffRequest Request(params InputFingerprint[] items) => new(EmissionFixtures.Options, _program.Metadata, Preparation(),
        EarlyCutoffFixtures.Observation(CompilationInputs.Empty with { Items = items.ToFrozenSet() }, CompilationInputs.Empty));

    private MethodInstanceModel Instance(string name)
    {
        var method = _program.Metadata.Methods.Single(method => method.Name == name && method.Key.Assembly.Name == "App");
        return new(method, CliTypeIdentity.FromDefinition(_program.Services.Types.GetTypeDefinition(method.DeclaringType)), [], method.Signature);
    }
}
