// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.PlatformServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.PlatformServices;

public sealed class PlatformServiceBindingResolverTests
{
    private readonly PlatformTypes _types = new();

    [Fact]
    public void ResolvesTheSelectedDeclarationsPlatform()
    {
        var platform = _types.Define("App", "Host", methods: [".ctor"]);
        var facts = new Facts(_types, platform, new("First"), new("Second"));

        var declared = Resolver(facts).Resolve(Metadata(), wasi: true);

        Assert.NotNull(declared);
        Assert.Equal(platform, declared.Constructor.DeclaringType);
        Assert.Equal("'App.Host', declared in Second", declared.Description);
        Assert.Equal((PlatformTypes.Application, true), (facts.Application, facts.Wasi));
    }

    [Fact]
    public void AProgramWithoutADeclarationHasNone() =>
        Assert.Null(Resolver(new Facts(_types, null)).Resolve(Metadata(), wasi: false));

    [Fact]
    public void AnAttributeThatNamesNoTypeIsRejected()
    {
        var failure = Assert.Throws<CompilerException>(() =>
            Resolver(new Facts(_types, null, new AssemblyIdentity("Host"))).Resolve(Metadata(), wasi: false));

        Assert.Equal(DiagnosticCode.PlatformService, failure.Diagnostic.Code);
        Assert.Contains("the NetWasmPlatformAttribute in 'Host' must name a platform type", failure.Message);
    }

    [Fact]
    public void RejectsMissingMetadata() =>
        Assert.Throws<ArgumentNullException>(() => Resolver(new Facts(_types, null)).Resolve(null!, wasi: false));

    [Fact]
    public void TheFactoryComposesTheResolver() => Assert.IsType<PlatformServiceBindingResolver>(
        new PlatformServiceBindingResolverFactory(new AssemblyAttributeDescriptorReaderFactory(), new CustomAttributeValueDecoderFactory())
            .Create(_types, _types, _types, _types, _types, _types, _types));

    private static MetadataCompilationSnapshot Metadata() => new([], PlatformTypes.Application, [], [], []);

    private PlatformServiceBindingResolver Resolver(Facts facts) =>
        new(facts, facts, facts, facts, _types, _types, _types, _types);

    // Declarations of which the last is selected, each naming the platform.
    private sealed class Facts(PlatformTypes types, CliTypeIdentity? platform, params AssemblyIdentity[] assemblies) :
        IPlatformDeclarationReader, IPlatformDeclarationSelector, IPlatformConstructorResolver,
        ICustomAttributeValueDecoderFactory, ICustomAttributeValueDecoder
    {
        public AssemblyIdentity? Application { get; private set; }

        public bool Wasi { get; private set; }

        public ImmutableArray<PlatformDeclaration> Read(MetadataCompilationSnapshot metadata) =>
            [.. assemblies.Select(assembly => new PlatformDeclaration(assembly, new(assembly, 1, 1, types.Attribute, new([], []))))];

        public PlatformDeclaration Select(ImmutableArray<PlatformDeclaration> declarations, AssemblyIdentity application)
        {
            Application = application;
            return declarations[^1];
        }

        public MethodInstanceModel Resolve(CliTypeIdentity type, bool wasi)
        {
            Wasi = wasi;
            var constructor = types.ResolveTypeIdentity(type).Methods[0];
            return types.ResolveMethodInstance(constructor.Assembly, constructor.MetadataToken, "", 0);
        }

        public ICustomAttributeValueDecoder Create(MetadataCompilationSnapshot metadata, ITypeDefinitionResolver definitions,
            ITypeIdentityResolver identities, IMethodInstanceResolver methods, EntityKey systemType)
        {
            Assert.Equal(types.FindType("System.Type", "a test").Key, systemType);
            return this;
        }

        public System.Reflection.Metadata.CustomAttributeValue<CliTypeIdentity> Decode(CustomAttributeDescriptor attribute)
        {
            Assert.Equal(assemblies[^1], attribute.Source);
            return new([new(types.FindIdentity("System.Type"), platform)], []);
        }
    }
}
