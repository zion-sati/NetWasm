// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Cleanups;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Cleanups;

using static CleanupFixtures;
using static ObjectReplacementFixtures;

public sealed class UnsharedObjectVerifierTests
{
    private readonly Parts _parts = new();

    private static StackValueTakerFinder Takers() => new(new StackEffectResolver(new OperandMethodResolver()));

    private UnsharedObjectVerifier Verifier() => new(new NonFallthroughEntryFinder(), _parts, Takers(), _parts, _parts);

    // The local's object is taken by the instruction right after the load, as the kind of use given.
    private bool IsUnshared(int kind, ObjectCall? passage = null)
    {
        (_parts.Kind, _parts.Passage) = ((ObjectArgumentUseKind)kind, passage);
        return Verifier().IsUnshared(Body(new CilBuilder().New(1).Load(1).Call(Dispose).Load(0).Op(CilOperation.Pop).Return()), 1, Pair);
    }

    [Theory]
    [InlineData((int)ObjectArgumentUseKind.Field, true)]
    [InlineData((int)ObjectArgumentUseKind.Looked, true)]
    [InlineData((int)ObjectArgumentUseKind.Returned, false)]
    [InlineData((int)ObjectArgumentUseKind.Passed, false)]
    [InlineData(-1, false)]
    public void AnObjectOnlyReadAndLookedAtIsUnshared(int kind, bool expected)
    {
        Assert.Equal(expected, IsUnshared(kind));
        Assert.Equal([(2, 3)], _parts.Asked);
    }

    // A method known only once it is inlined may keep the object.
    [Fact]
    public void AnObjectPassedToAMethodThatOnlyUsesItIsUnshared()
    {
        Assert.True(IsUnshared((int)ObjectArgumentUseKind.Passed, new(3, Dispose, 0)));
        Assert.False(IsUnshared((int)ObjectArgumentUseKind.Passed, new(3, Dispose, 0) { Opens = true }));
    }

    [Fact]
    public void AnObjectWhoseAddressOrTakerIsUnknownIsShared()
    {
        Assert.False(Verifier().IsUnshared(Body(new CilBuilder().New(1).Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop).Return()), 1, Pair));
        // Two paths' values meet at the pop.
        Assert.False(Verifier().IsUnshared(Body(new CilBuilder().New(1).This().Branch(CilOperation.BranchIfTrue, "other").Load(1)
            .Branch(CilOperation.Branch, "end").Label("other").Load(0).Label("end").Op(CilOperation.Pop).Return()), 1, Pair));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var entries = new NonFallthroughEntryFinder();
        var body = Body(new CilBuilder().Return());
        Assert.Throws<ArgumentNullException>(() => new UnsharedObjectVerifier(null!, _parts, Takers(), _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new UnsharedObjectVerifier(entries, null!, Takers(), _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new UnsharedObjectVerifier(entries, _parts, null!, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new UnsharedObjectVerifier(entries, _parts, Takers(), null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new UnsharedObjectVerifier(entries, _parts, Takers(), _parts, null!));
        Assert.Throws<ArgumentNullException>(() => Verifier().IsUnshared(null!, 1, Pair));
        Assert.Throws<ArgumentNullException>(() => Verifier().IsUnshared(body, 1, null!));
    }

    private sealed class Parts : IObjectReplacementMethodReader, IObjectConsumerClassifier, IObjectPassageReader
    {
        public ObjectArgumentUseKind Kind { get; set; }

        public ObjectCall? Passage { get; set; }

        public List<(int Load, int Consumer)> Asked { get; } = [];

        public ObjectReplacementMethod Read(CilMethodBody body, IReadOnlySet<int> entries) => Facts(body);

        public ObjectArgumentUse? Classify(ObjectReplacementMethod method, int load, int consumer, CliTypeIdentity exactType)
        {
            Assert.Equal(Pair, exactType);
            Asked.Add((load, consumer));
            return Enum.IsDefined(Kind) ? new(Kind, load) : null;
        }

        public ObjectCall? Read(ObjectReplacementMethod method, int load, CliTypeIdentity exactType) => Passage;
    }
}
