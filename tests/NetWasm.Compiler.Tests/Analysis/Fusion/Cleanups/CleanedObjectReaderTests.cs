// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Cleanups;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Cleanups;

using static CleanupFixtures;
using static ObjectReplacementFixtures;

public sealed class CleanedObjectReaderTests
{
    // The region protects offsets 4 and 5, and its handler is 6 and 7.
    private static readonly CilExceptionRegion Protected = Region(CilExceptionRegionKind.Finally, 4, 2, 6, 2);
    private readonly Verifiers _verifiers = new();

    private CliTypeIdentity? Read(CilBuilder code) => new CleanedObjectReader(_verifiers, _verifiers).Read(Body(code), 1, Protected);

    [Fact]
    public void ALocalGivenNewObjectsOfOneClassHoldsOne()
    {
        Assert.Equal(Pair, Read(new CilBuilder().New(1).Return()));
        Assert.Equal(Pair, Read(new CilBuilder().New(1).New(1).Return()));
        // What other locals hold does not count.
        Assert.Equal(Pair, Read(new CilBuilder().New(1).Copy(1, 0).Return()));
        Assert.Equal([1, 1, 1], _verifiers.Locals);
    }

    [Fact]
    public void ALocalGivenAnythingElseHoldsNoKnownObject()
    {
        Assert.Null(Read(new CilBuilder().New(0).Return()));
        Assert.Null(Read(new CilBuilder().New(1).Copy(0, 1).Return()));
        Assert.Null(Read(new CilBuilder().New(1).New(1, Constructor(2) with { DeclaringType = Other }).Return()));
        Assert.Empty(_verifiers.Locals);
    }

    // The object the cleanup finds could be another one than the one that failed.
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void ALocalGivenAnObjectInTheRegionHoldsNoKnownObject(int nops)
    {
        var code = new CilBuilder().New(1);
        for (var i = 0; i < nops; i++) code.Op(CilOperation.Nop);

        Assert.Null(Read(code.New(1).Return()));
    }

    [Fact]
    public void AnObjectSharedOrReadAfterwardsIsNone()
    {
        _verifiers.IsShared = true;
        Assert.Null(Read(new CilBuilder().New(1).Return()));
        _verifiers.IsShared = false;
        _verifiers.IsRead = true;
        Assert.Null(Read(new CilBuilder().New(1).Return()));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var body = Body(new CilBuilder().Return());
        var reader = new CleanedObjectReader(_verifiers, _verifiers);
        Assert.Throws<ArgumentNullException>(() => new CleanedObjectReader(null!, _verifiers));
        Assert.Throws<ArgumentNullException>(() => new CleanedObjectReader(_verifiers, null!));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, 1, Protected));
        Assert.Throws<ArgumentNullException>(() => reader.Read(body, 1, null!));
    }

    private sealed class Verifiers : IUnsharedObjectVerifier, IRegionLocalVerifier
    {
        public List<int> Locals { get; } = [];

        public bool IsShared { get; set; }

        public bool IsRead { get; set; }

        public bool IsUnshared(CilMethodBody body, int local, CliTypeIdentity type)
        {
            Assert.Equal(Pair, type);
            Locals.Add(local);
            return !IsShared;
        }

        public bool EndsWith(CilMethodBody body, int local, CilExceptionRegion region)
        {
            Assert.Same(Protected, region);
            return !IsRead;
        }
    }
}
