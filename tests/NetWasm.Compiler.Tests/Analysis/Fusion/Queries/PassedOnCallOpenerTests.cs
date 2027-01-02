// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

// A nop is a call, and opening it leaves a nop in its place for as many levels as there are.
public sealed class PassedOnCallOpenerTests
{
    private static readonly CilMethodBody Body = Lined(new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop).Return(), 40, 50, 60);

    [Fact]
    public void TheCallsPassedOnAreOpenedTogetherDownToTheObjects()
    {
        var parts = new Parts(levels: 3);

        Assert.Equal(3, Create(parts).Open(Root, Body, [0, 2])!.MaxStack - Body.MaxStack);
        Assert.Equal(["0,2", "0,2", "0,2"], parts.Opened);
    }

    [Fact]
    public void CallsThatStayClosedAreNotOpened() => Assert.Null(Create(new Parts(levels: 3, closed: 1)).Open(Root, Body, [0]));

    // What is open so far is tried.
    [Fact]
    public void ACallThatStaysClosedOnTheWayEndsIt() => Assert.Equal(1, Create(new Parts(levels: 3, closed: 2)).Open(Root, Body, [0])!.MaxStack - Body.MaxStack);

    [Fact]
    public void MethodsThatReturnEachOthersResultsEnd()
    {
        var parts = new Parts(levels: int.MaxValue);
        Create(parts).Open(Root, Body, [1]);

        Assert.Equal(PassedOnCallOpener.MaximumLevels, parts.Opened.Count);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var parts = new Parts(levels: 1);

        Assert.Throws<ArgumentNullException>("opener", () => new PassedOnCallOpener(null!, parts));
        Assert.Throws<ArgumentNullException>("factories", () => new PassedOnCallOpener(parts, null!));
        Assert.Throws<ArgumentNullException>("body", () => Create(parts).Open(Root, null!, []));
        Assert.Throws<ArgumentNullException>("calls", () => Create(parts).Open(Root, Body, null!));
    }

    private static PassedOnCallOpener Create(Parts parts) => new(parts, parts);

    private sealed class Parts(int levels, int closed = 0) : ICallOpener, IObjectFactoryCallFinder
    {
        public List<string> Opened { get; } = [];

        public CilMethodBody? Open(MethodInstanceModel method, CilMethodBody body, ImmutableHashSet<int> calls)
        {
            Opened.Add(string.Join(',', calls.Order()));
            return Opened.Count == closed ? null : body with { MaxStack = body.MaxStack + 1 };
        }

        public ImmutableArray<ImmutableHashSet<int>> Find(CilMethodBody body) => Opened.Count < levels ? [[0, 2], [1]] : [];
    }
}
