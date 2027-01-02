// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;
using static Paths.JoinedBodies;

public sealed class RememberedRoundsTests
{
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private readonly Rounds _rounds = new();

    private static CilMethodBody Empty() => Body(new CilBuilder().Return()) with { MethodInstance = Root };

    [Fact]
    public void TheSameBodyIsRunOnce()
    {
        var remembered = new RememberedRounds(_rounds);
        var body = Empty();

        var first = remembered.Inline(new(Root, Validated(body)));

        Assert.NotSame(body, first);
        Assert.Same(first, remembered.Inline(new(Root, Validated(body))));
        Assert.Equal(1, _rounds.Count);
    }

    [Fact]
    public void AnotherBodyIsRunForItself()
    {
        var remembered = new RememberedRounds(_rounds);

        Assert.NotSame(remembered.Inline(new(Root, Validated(Empty()))), remembered.Inline(new(Root, Validated(Empty()))));
        Assert.Equal(2, _rounds.Count);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new RememberedRounds(null!));
        Assert.Throws<ArgumentNullException>(() => new RememberedRounds(_rounds).Inline(null!));
    }

    private sealed class Rounds : IInliningRounds
    {
        public int Count { get; private set; }

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            Count++;
            return Empty();
        }
    }
}
