// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using Xunit;

namespace NetWasm.Compiler.Tests;

public sealed class AttributeTypeFilterFactoryTests : IDisposable
{
    private readonly LoadedFields _program = new("""
        public interface IMark { }
        public class OneAttribute : System.Attribute, IMark { }
        public class LaterAttribute : OneAttribute { }
        """);

    // The filter reads the program's own base types and interfaces.
    [Theory]
    [InlineData("LaterAttribute", "OneAttribute", true)]
    [InlineData("LaterAttribute", "IMark", true)]
    [InlineData("OneAttribute", "LaterAttribute", false)]
    public void TheFilterKnowsTheProgramsTypes(string attribute, string asked, bool matches) =>
        Assert.Equal(matches, Factory([]).Create(_program.Metadata, _program.Services).Matches(Identity(attribute), Identity(asked)));

    [Fact]
    public void NeedsItsInputs()
    {
        string[] names = ["relationships", "interfaces", "baseTypes", "finders", "identities"];
        foreach (var name in names) Assert.Throws<ArgumentNullException>(name, () => Factory([name]));
        Assert.Throws<ArgumentNullException>("snapshot", () => Factory([]).Create(null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => Factory([]).Create(_program.Metadata, null!));
    }

    public void Dispose() => _program.Dispose();

    private CliTypeIdentity Identity(string name) => _program.Service<ITypeIdentityResolverFactory>().Create(_program.Metadata)
        .GetTypeIdentity(_program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name).Key);

    private AttributeTypeFilterFactory Factory(string[] without)
    {
        return new(Service<IUnrememberedTypeRelationshipClassifierFactory>("relationships"), Service<IImplementedInterfaceResolverFactory>("interfaces"),
            Service<IMetadataIdentityBaseTypeResolverFactory>("baseTypes"), Service<ITypeFinderFactory>("finders"), Service<ITypeIdentityResolverFactory>("identities"));

        T Service<T>(string name) where T : class => without.Contains(name) ? null! : _program.Service<T>();
    }
}
