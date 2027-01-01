// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class DelegateMemberItemReaderTests
{
    private static readonly MethodInstanceModel Caller = Method(0x06000001), Invoke = Method(0x06000002), Other = Method(0x06000003);
    private static readonly MethodInstanceModel Constructor = Method(0x06000004) with { Definition = Method(0x06000004).Definition with { DeclaringType = new(App, 0x02000030) } };

    [Fact]
    public void WhatMakesAndCallsDelegatesIsHeld()
    {
        var hasher = new ProgramItemHasher();
        ManagedCallSite[] calls = [Site(ManagedCallOperation.Direct, Invoke), Site(ManagedCallOperation.Virtual, Invoke), Site(ManagedCallOperation.LoadFunction, Invoke), Site(ManagedCallOperation.Construct, Constructor)];
        var analysis = EditedMethodFixtures.Analysis(Caller);
        analysis = analysis with
        {
            Instructions = analysis.Instructions with { CallSites = [.. calls, Site(ManagedCallOperation.LoadVirtualFunction, Invoke), Site(ManagedCallOperation.Virtual, Other), Site(ManagedCallOperation.Construct, Other)], CallableMethods = [Invoke, Other] },
        };

        Assert.Equal(calls.Select(site => hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site))).Append(hasher.Hash(ProgramItemKinds.CallableMethods, Invoke.CanonicalName)),
            new DelegateMemberItemReader(new Invoked(), hasher).Read(analysis, NoSites, Program(), Metadata()));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new DelegateMemberItemReader(new Invoked(), new ProgramItemHasher());

        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, Program(), Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(EditedMethodFixtures.Analysis(Caller), NoSites, Program(), null!));
        Assert.Throws<ArgumentNullException>("invoked", () => new DelegateMemberItemReader(null!, new ProgramItemHasher()));
        Assert.Throws<ArgumentNullException>("hasher", () => new DelegateMemberItemReader(new Invoked(), null!));
    }

    private static ManagedCallSite Site(ManagedCallOperation operation, MethodInstanceModel target) =>
        new(new(new(Caller.CanonicalName), 3), operation, new(target.CanonicalName), target, null);

    // Type 0x02000030 is a delegate.
    private static ProgramMetadataServices Metadata() => new(ValidationTestData.Types(), ValidationTestData.Fields(), ValidationTestData.Methods(), ValidationTestData.Symbols(), new Delegates(), null!, new(() => null!))
    { RemainingTypes = new HashSet<EntityKey>() };

    private sealed class Delegates : ITypeClassifier
    {
        public bool IsDelegateType(EntityKey type) => type.MetadataToken == 0x02000030;
    }

    private sealed class Invoked : IInvokedDelegateReaderFactory, IInvokedDelegateReader
    {
        public IInvokedDelegateReader Create(ITypeRepository types, IMethodRepository methods, ITypeClassifier typeClassifier) => this;

        public IEnumerable<MethodInstanceModel> Read(IEnumerable<CilInstruction> instructions)
        {
            Assert.NotEmpty(instructions);
            return [Invoke];
        }
    }
}
