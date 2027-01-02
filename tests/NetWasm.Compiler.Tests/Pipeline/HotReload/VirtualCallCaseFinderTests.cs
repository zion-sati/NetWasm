// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Units;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class VirtualCallCaseFinderTests
{
    private static readonly ManagedMethodBody Calls = TypeCaseFixtures.Body(CilOperation.CallVirtual);

    // A call of the shared body of one of object's methods has none itself, and nothing answers for a final method but itself.
    [Theory]
    [InlineData(false, false, false, nameof(UnitTypeCaseReason.VirtualCall))]
    [InlineData(true, false, false, nameof(UnitTypeCaseReason.SharedVirtualCall))]
    [InlineData(false, true, false, null)]
    [InlineData(false, false, true, null)]
    public void ACallHasThemInPlaceOrInTheFunctionThatServesIt(bool shared, bool sharesObjectDispatch, bool isFinal, string? reason)
    {
        var declaration = TypeCaseFixtures.Declaration;
        declaration = declaration with { Definition = declaration.Definition with { IsFinal = isFinal } };
        var sites = TypeCaseFixtures.Sites(TypeCaseFixtures.Site(Calls) with { Declaration = declaration, SharesObjectDispatch = sharesObjectDispatch });

        Assert.Equal(reason is null ? [] : [new TypeCase(Enum.Parse<UnitTypeCaseReason>(reason), declaration, shared ? null : Calls.Method)], new VirtualCallCaseFinder(new Policies(shared)).Find([TypeCaseFixtures.Body(CilOperation.CallVirtual, 2), Calls], sites, TypeCaseFixtures.NoIntrinsics));
    }

    [Fact]
    public void OnlyACallHasThemInPlace()
    {
        var finder = new VirtualCallCaseFinder(new Policies(false));
        var sites = TypeCaseFixtures.Sites();

        Assert.Empty(finder.Find([Calls], sites, TypeCaseFixtures.NoIntrinsics));
        // A pointer to a virtual method is found by itself, and another call of the method has its own site.
        Assert.Empty(finder.Find([TypeCaseFixtures.Body(CilOperation.LoadVirtualFunction)], TypeCaseFixtures.Sites(TypeCaseFixtures.Site(Calls)), TypeCaseFixtures.NoIntrinsics));
        Assert.Empty(finder.Find([Calls], TypeCaseFixtures.Sites(TypeCaseFixtures.Site(Calls) with { IlOffset = 1 }), TypeCaseFixtures.NoIntrinsics));
        Assert.Throws<ArgumentNullException>("policies", () => new VirtualCallCaseFinder(null!));
        Assert.Throws<ArgumentNullException>("methods", () => finder.Find(null!, sites, TypeCaseFixtures.NoIntrinsics));
        Assert.Throws<ArgumentNullException>("sites", () => finder.Find([Calls], null!, TypeCaseFixtures.NoIntrinsics));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find([Calls], sites, null!));
    }

    // A struct's base.Equals has a site only since what it does depends on the object.
    [Fact]
    public void ACallThatDependsOnTheObjectHasThemInPlace()
    {
        var caller = TypeCaseFixtures.Body(CilOperation.Call);

        Assert.Equal([new(UnitTypeCaseReason.VirtualCall, TypeCaseFixtures.Declaration, caller.Method)],
            new VirtualCallCaseFinder(new Policies(false)).Find([caller], TypeCaseFixtures.Sites(TypeCaseFixtures.Site(caller)), TypeCaseFixtures.NoIntrinsics));
    }

    // However many calls a method has, it is there once.
    [Fact]
    public void TheCallsOfAMethodThatShareTheirCasesAreOne()
    {
        var other = TypeCaseFixtures.Body(CilOperation.CallVirtual, 2);
        var sites = TypeCaseFixtures.Sites(TypeCaseFixtures.Site(Calls), TypeCaseFixtures.Site(other));

        Assert.Equal([new(UnitTypeCaseReason.SharedVirtualCall, TypeCaseFixtures.Declaration, null)], new VirtualCallCaseFinder(new Policies(true)).Find([Calls, other], sites, TypeCaseFixtures.NoIntrinsics));
    }

    private sealed class Policies(bool shared) : ISharedVirtualDispatchPolicyFactory, ISharedVirtualDispatchPolicy
    {
        public ISharedVirtualDispatchPolicy Create(IRuntimeIntrinsicRegistry intrinsics) => this;

        public bool Shares(DispatchCallSiteModel site) => shared;
    }
}
