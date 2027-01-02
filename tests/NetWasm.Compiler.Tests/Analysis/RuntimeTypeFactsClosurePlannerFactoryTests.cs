// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class RuntimeTypeFactsClosurePlannerFactoryTests
{
    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields("");
        var (bases, types, identityBases) = (program.Service<IBaseTypeResolverFactory>(), program.Service<ITypeFinderFactory>(), program.Service<IBaseTypeIdentityResolverFactory>());
        var (identities, interfaces, nullable) = (program.Service<ITypeIdentityResolverFactory>(), program.Service<IImplementedInterfaceResolverFactory>(), program.Service<INullableTypeResolver>());
        var factory = program.Service<IRuntimeTypeFactsClosurePlannerFactory>();

        Assert.Throws<ArgumentNullException>("bases", () => new RuntimeTypeFactsClosurePlannerFactory(null!, types, identityBases, identities, interfaces, nullable));
        Assert.Throws<ArgumentNullException>("types", () => new RuntimeTypeFactsClosurePlannerFactory(bases, null!, identityBases, identities, interfaces, nullable));
        Assert.Throws<ArgumentNullException>("identityBases", () => new RuntimeTypeFactsClosurePlannerFactory(bases, types, null!, identities, interfaces, nullable));
        Assert.Throws<ArgumentNullException>("identities", () => new RuntimeTypeFactsClosurePlannerFactory(bases, types, identityBases, null!, interfaces, nullable));
        Assert.Throws<ArgumentNullException>("interfaces", () => new RuntimeTypeFactsClosurePlannerFactory(bases, types, identityBases, identities, null!, nullable));
        Assert.Throws<ArgumentNullException>("nullableTypes", () => new RuntimeTypeFactsClosurePlannerFactory(bases, types, identityBases, identities, interfaces, null!));
        Assert.Throws<ArgumentNullException>("snapshot", () => factory.Create(null!, program.Services.TypeDefinitions));
        Assert.Throws<ArgumentNullException>("definitions", () => factory.Create(program.Metadata, null!));
    }
}
