// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ReturnedMemberObstacleFinderTests : IDisposable
{
    private readonly LoadedFields _program = new("""
        public class Plain { public static int Old = 3; public int Own; public static int Size => 4; public static int Later() => 5; }
        public enum Kind { One }
        """);

    public void Dispose() => _program.Dispose();

    // The code that names it is compiled with it, and what else reaches it is in the shape of its type.
    [Fact]
    public void AMemberThatOnlyCodeNamesIsNoObstacle()
    {
        Assert.Null(Find());
        Assert.Null(Find(Field("Old"), Field("Own"), Method("Later"), Property));
    }

    [Theory]
    [MemberData(nameof(EditedMethodFixtures.HostEntries), MemberType = typeof(EditedMethodFixtures))]
    public void AMethodThatAHostCallsIsOne(string entry)
    {
        var method = EditedMethodFixtures.Enter(EditedMethodFixtures.Method(0x06000009).Definition with { Name = "New" }, entry);

        Assert.Equal("App:0x02000001::New is back, and a host can call it", new ReturnedMemberObstacleFinder(new LambdaClassClassifier()).Find(
            Request(0x06000009), EditedMethodFixtures.Metadata(methods: new Methods(method))));
    }

    [Fact]
    public void AStaticConstructorHasNotRun() => Assert.EndsWith(" is back, and has not run", Find(Method(".cctor")));

    // It makes the object that the lambdas without captures share.
    [Fact]
    public void TheStaticConstructorOfTheLambdasIsNoObstacle()
    {
        using var program = new LoadedFields("public class Plain { public static int Twice(int value) { System.Func<int, int> twice = x => x * 2; return twice(value); } }");
        var constructor = program.Metadata.Methods.Single(static method => method.Key.Assembly.Name == "App" && method.Name == ".cctor").Key.MetadataToken;

        Assert.Null(new ReturnedMemberObstacleFinder(new LambdaClassClassifier()).Find(Request(constructor) with { Metadata = program.Metadata }, program.Services));
    }

    [Fact]
    public void AnEnumMayShowItsMembersName() => Assert.Equal("Kind.One is back, and the app may show its name", Find(Field("One")));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new ReturnedMemberObstacleFinder(new LambdaClassClassifier());

        Assert.Throws<ArgumentNullException>("lambdas", () => new ReturnedMemberObstacleFinder(null!));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(Request(), null!));
    }

    private int Property => _program.Metadata.Assemblies.Single(static assembly => assembly.Identity.Name == "App").Properties.Keys.Single();

    private int Field(string name) => _program.Field(name).Key.MetadataToken;

    private int Method(string name) => _program.Metadata.Methods.Single(method => method.Key.Assembly.Name == "App" && method.Name == name).Key.MetadataToken;

    private string? Find(params int[] returned) => new ReturnedMemberObstacleFinder(new LambdaClassClassifier()).Find(Request(returned), _program.Services);

    private EarlyCutoffRequest Request(params int[] returned) => new(EmissionFixtures.Options, _program.Metadata, null!, StageFixtures.Inputs with
    {
        Changes = new([new("App", AssemblyInputChange.BodiesChanged, []) { Returned = [.. returned] }], 0),
    });

    private sealed class Methods(MethodDefinitionModel method) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => key == method.Key ? method : throw new KeyNotFoundException();
    }
}
