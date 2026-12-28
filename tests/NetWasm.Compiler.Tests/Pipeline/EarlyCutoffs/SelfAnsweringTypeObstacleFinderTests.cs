// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class SelfAnsweringTypeObstacleFinderTests
{
    private const string Source = """
        public interface IKnown { }
        public class Plain : IKnown { }
        public class Caster : System.Runtime.InteropServices.IDynamicInterfaceCastable
        {
            public bool IsInterfaceImplemented(System.RuntimeTypeHandle type, bool required) => false;
            public System.RuntimeTypeHandle GetInterfaceImplementation(System.RuntimeTypeHandle type) => default;
        }
        public class LaterCaster : Caster { }
        public abstract class Library : System.Reflection.Assembly { }
        """;

    [Theory]
    [InlineData("Plain", null)]
    [InlineData("Caster", "casts")]
    [InlineData("LaterCaster", "casts")]
    [InlineData("Library", "queries of an assembly's attributes")]
    public void ATypeWhoseObjectsAnswerForThemselvesIsAnObstacle(string name, string? answers)
    {
        using var program = new LoadedFields(Source);
        var type = program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name);

        var found = Finder(program).Find(type, RoundFixtures.Kept(EditedMethodFixtures.Program()), Request(program), program.Services);

        Assert.Equal(answers is null ? null : $"{program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata).GetTypeIdentity(type.Key)} is new and answers {answers} itself", found);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields(Source);
        var type = program.Metadata.Types.First();
        var (bases, interfaces, identities) = (program.Service<IMetadataIdentityBaseTypeResolverFactory>(), program.Service<IImplementedInterfaceResolverFactory>(), program.Service<ITypeIdentityResolverFactory>());
        var (finder, kept, request) = (Finder(program), RoundFixtures.Kept(EditedMethodFixtures.Program()), Request(program));

        Assert.Throws<ArgumentNullException>("bases", () => new SelfAnsweringTypeObstacleFinder(null!, interfaces, identities));
        Assert.Throws<ArgumentNullException>("interfaces", () => new SelfAnsweringTypeObstacleFinder(bases, null!, identities));
        Assert.Throws<ArgumentNullException>("identities", () => new SelfAnsweringTypeObstacleFinder(bases, interfaces, null!));
        Assert.Throws<ArgumentNullException>("type", () => finder.Find(null!, kept, request, program.Services));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find(type, kept, null!, program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(type, kept, request, null!));
    }

    private static EarlyCutoffRequest Request(LoadedFields program) => RoundFixtures.Request() with { Metadata = program.Metadata };

    private static SelfAnsweringTypeObstacleFinder Finder(LoadedFields program) => new(program.Service<IMetadataIdentityBaseTypeResolverFactory>(),
        program.Service<IImplementedInterfaceResolverFactory>(), program.Service<ITypeIdentityResolverFactory>());
}
