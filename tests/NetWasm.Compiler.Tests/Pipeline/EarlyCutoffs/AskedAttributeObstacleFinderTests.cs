// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AskedAttributeObstacleFinderTests : IDisposable
{
    private readonly LoadedFields _program = new("""
        using System;

        public interface IMark { }
        public class OneAttribute : Attribute { }
        public class LaterOneAttribute : OneAttribute, IMark { }
        public class OtherAttribute : Attribute { }
        public class TagAttribute<T> : Attribute { }

        [One] public class Marked { }
        public class Derived : Marked { }
        [LaterOne] public class Later { }
        [Other] public class Unasked { }
        [Tag<int>] public class Tagged { }
        """);

    // An attribute answers a query for its own type, a base of it, an interface it implements or its generic definition.
    [Theory]
    [InlineData("Marked", "OneAttribute", "OneAttribute")]
    [InlineData("Derived", "OneAttribute", "OneAttribute")]
    [InlineData("Later", "OneAttribute", "LaterOneAttribute")]
    [InlineData("Later", "IMark", "LaterOneAttribute")]
    [InlineData("Tagged", "TagAttribute`1", "TagAttribute`1")]
    [InlineData("Marked", "LaterOneAttribute", null)]
    [InlineData("Unasked", "OneAttribute", null)]
    [InlineData("Marked", null, null)]
    public void AnAttributeTheProgramAsksForIsAnObstacle(string added, string? asked, string? found)
    {
        var obstacle = Find(added, asked, gone: null);

        if (found is null)
        {
            Assert.Null(obstacle);
            return;
        }
        Assert.StartsWith($"{Identity(added)} is new and has ", obstacle, StringComparison.Ordinal);
        Assert.Contains(found, obstacle, StringComparison.Ordinal);
        Assert.EndsWith(", which the program asks its types for", obstacle, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAttributeTypeThatIsGoneIsAnObstacle()
    {
        Assert.Equal($"{Identity("OneAttribute")} is gone", Find("Unasked", "OneAttribute", gone: "OneAttribute"));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var parts = Parts(gone: null);
        string[] names = ["declared", "removed", "filters", "identities"];
        for (var part = 0; part < parts.Length; part++)
        {
            var some = parts.Select((value, at) => at == part ? null : value).ToArray();
            Assert.Throws<ArgumentNullException>(names[part], () => Made(some));
        }
        var (finder, kept, request) = (Made(parts), Kept(asked: null), Request());
        Assert.Throws<ArgumentNullException>("type", () => finder.Find(null!, kept, request, _program.Services));
        Assert.Throws<ArgumentNullException>("kept", () => finder.Find(Type("Marked"), null!, request, _program.Services));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find(Type("Marked"), kept, null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(Type("Marked"), kept, request, null!));
    }

    public void Dispose() => _program.Dispose();

    private string? Find(string added, string? asked, string? gone) => Made(Parts(gone)).Find(Type(added), Kept(asked), Request(), _program.Services);

    private TypeDefinitionModel Type(string name) => _program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name);

    private CliTypeIdentity Identity(string name) => _program.Service<ITypeIdentityResolverFactory>().Create(_program.Metadata).GetTypeIdentity(Type(name).Key);

    private EarlyCutoffRequest Request() => RoundFixtures.Request() with { Metadata = _program.Metadata };

    private KeptCompilation Kept(string? asked) => RoundFixtures.Kept(EditedMethodFixtures.Program() with { AskedAttributes = asked is null ? [] : [Identity(asked)] });

    private object?[] Parts(string? gone) =>
    [
        _program.Service<IDeclaredAttributeTypeReader>(), new Gone(gone is null ? null : Identity(gone)), _program.Service<IAttributeTypeFilterFactory>(),
        _program.Service<ITypeIdentityResolverFactory>(),
    ];

    private static AskedAttributeObstacleFinder Made(object?[] part) => new((IDeclaredAttributeTypeReader)part[0]!, (IRemovedTypeFinderFactory)part[1]!,
        (IAttributeTypeFilterFactory)part[2]!, (ITypeIdentityResolverFactory)part[3]!);

    private sealed class Gone(CliTypeIdentity? gone) : IRemovedTypeFinderFactory, IRemovedTypeFinder
    {
        public IRemovedTypeFinder Create(EarlyCutoffRequest request) => this;

        public CliTypeIdentity? Find(CliTypeIdentity type) => type.Equals(gone) ? type : null;
    }
}
