// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class RememberedObjectInlinerTests
{
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private static readonly CilMethodBody Asked = Empty();
    private readonly Inliner _inliner = new();

    private static CilMethodBody Empty() => Body(new CilBuilder().Return()) with { MethodInstance = Root };

    [Fact]
    public void TheSameQuestionIsAnsweredOnce()
    {
        var remembered = new RememberedObjectInliner(_inliner);

        var first = remembered.Inline(Root, Asked, 50, 8);

        Assert.Equal(new(first.Body, 1, 2), first);
        Assert.Equal(first, remembered.Inline(Root, Asked, 50, 8));
        Assert.Equal(1, _inliner.Count);
    }

    [Fact]
    public void AnythingElseAskedIsAnotherQuestion()
    {
        var remembered = new RememberedObjectInliner(_inliner);
        remembered.Inline(Root, Asked, 50, 8);

        Assert.Equal(2, remembered.Inline(Root, Empty(), 50, 8).BroughtIn);
        Assert.Equal(3, remembered.Inline(Root, Asked, 51, 8).BroughtIn);
        Assert.Equal(4, remembered.Inline(Root, Asked, 51, 7).BroughtIn);
        Assert.Equal(4, _inliner.Count);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new RememberedObjectInliner(null!));
        Assert.Throws<ArgumentNullException>(() => new RememberedObjectInliner(_inliner).Inline(null!, Asked, 1, 1));
        Assert.Throws<ArgumentNullException>(() => new RememberedObjectInliner(_inliner).Inline(Root, null!, 1, 1));
    }

    private sealed class Inliner : IPassedObjectInliner
    {
        public int Count { get; private set; }

        public PassedObjectInlining Inline(MethodInstanceModel method, CilMethodBody body, int maximumInstructions, int maximumDepth) =>
            new(Empty(), ++Count, 2);
    }
}
