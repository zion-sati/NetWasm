// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class DispatchedMethodReaderTests
{
    private static readonly MethodInstanceModel Caller = Method(0x06000001);
    private static readonly MethodInstanceModel Declared = Method(0x06000002, isVirtual: true);
    private static readonly MethodInstanceModel Override = Method(0x06000003, isVirtual: true);
    private static readonly MethodInstanceModel Instance = Instantiation(0x06000004);
    private static readonly ProgramItemHasher Hasher = new();

    // As the dispatch and as the call's site; two types that share an override give it once.
    [Fact]
    public void AVirtualCallMayRunEachOverride()
    {
        var site = new ManagedCallSite(new(new(Caller.CanonicalName), 3), ManagedCallOperation.Virtual, new(Declared.CanonicalName), Declared, null);
        var dispatch = Hasher.Hash(ProgramItemKinds.Dispatches, $"{(int)CilOperation.CallVirtual}:{Declared.CanonicalName}:");
        var call = Hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site));

        Assert.Equal([new(dispatch, Override.Definition), new(dispatch, Instance.Definition, Instance), new(call, Override.Definition), new(call, Instance.Definition, Instance)],
            new DispatchedMethodReader(Hasher).Read(Calls(CilOperation.CallVirtual, site), Sites(Override, Override, Instance), EditedMethodFixtures.Metadata()));
    }

    // The address of an override needs a place in the table too.
    [Fact]
    public void AVirtualMethodsAddressIsNoCall() => Assert.Empty(new DispatchedMethodReader(Hasher).Read(
        Calls(CilOperation.LoadVirtualFunction), Sites(Override), EditedMethodFixtures.Metadata()));

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new DispatchedMethodReader(Hasher);

        Assert.Throws<ArgumentNullException>("hasher", () => new DispatchedMethodReader(null!));
        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("sites", () => reader.Read(EditedMethodFixtures.Analysis(Caller), null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(EditedMethodFixtures.Analysis(Caller), NoSites, null!));
    }

    private static ReachableMethodAnalysis Calls(CilOperation operation, params ManagedCallSite[] sites)
    {
        var analysis = EditedMethodFixtures.Analysis(Caller);
        return analysis with
        {
            Instructions = analysis.Instructions with
            {
                Dispatches = [new("site", new DispatchDeclaration(Caller.CanonicalName, 3, Declared, operation, null))],
                CallSites = [.. sites],
            },
        };
    }

    private static AnalyzedSites Sites(params MethodInstanceModel[] overrides) => NoSites with
    {
        DispatchCallSites = ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add("site",
            new(Caller.CanonicalName, 3, Declared, [.. overrides.Select(static method => new DispatchTargetModel(method.DeclaringType, method))])),
    };
}
