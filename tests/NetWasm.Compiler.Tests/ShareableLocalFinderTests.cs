// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.SlotSharingFixtures;

namespace NetWasm.Compiler.Tests;

// The locals that may share slots: neither pinned, address-taken nor read by a protected block's entry, and at least two
// of them of one type.
public sealed class ShareableLocalFinderTests
{
    [Fact]
    public void LocalsOfOneTypeAreCandidatesWithTheirTypes()
    {
        var body = Body([IntType, IntType, BoolType], Code());

        var locals = Assert.IsType<ShareableLocals>(new ShareableLocalFinder().Find(body));

        Assert.Equal([true, true, true], locals.Candidates);
        Assert.Equal([(CliValueKind.I4, IntType), (CliValueKind.I4, IntType), (CliValueKind.I4, BoolType)], locals.Types);
    }

    [Fact]
    public void ABoolAndAnIntAreTwoTypesThoughBothAreI4()
    {
        Assert.Null(new ShareableLocalFinder().Find(Body([IntType, BoolType], Code())));
    }

    [Fact]
    public void APinnedLocalIsNoCandidate()
    {
        var body = Body([IntType, IntType, IntType], Code()) with { PinnedLocals = [1] };

        var locals = Assert.IsType<ShareableLocals>(new ShareableLocalFinder().Find(body));

        Assert.Equal([true, false, true], locals.Candidates);
    }

    [Fact]
    public void ALocalAProtectedBlockReadsAtItsEntryIsNoCandidate()
    {
        var body = Body([IntType, IntType, IntType], Code()) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, new EntityKey(Assembly, 0x02000009), null) { PassThroughLocal = 2 }],
        };

        var locals = Assert.IsType<ShareableLocals>(new ShareableLocalFinder().Find(body));

        Assert.Equal([true, true, false], locals.Candidates);
    }

    [Fact]
    public void ALocalWhoseAddressIsTakenIsNoCandidate()
    {
        var code = new CilBuilder().Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop).Return().Build();

        var locals = Assert.IsType<ShareableLocals>(new ShareableLocalFinder().Find(Body([IntType, IntType, IntType], code)));

        Assert.Equal([false, true, true], locals.Candidates);
    }

    // Two locals of one type, one of them pinned: nothing can share.
    [Fact]
    public void WithoutTwoCandidatesOfOneTypeNothingCanShare()
    {
        var body = Body([IntType, IntType, BoolType], Code()) with { PinnedLocals = [0] };

        Assert.Null(new ShareableLocalFinder().Find(body));
    }

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => new ShareableLocalFinder().Find(null!));

    private static ImmutableArray<CilInstruction> Code() => new CilBuilder().Return().Build();
}
