// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Reach;

public sealed class RunningCodeTests
{
    [Fact]
    public void AMethodAndABlockTakeOneTurn()
    {
        var code = new RunningCode();
        Assert.True(code.IsSettled);
        code.Reach(Main);
        code.Reach(Main);
        Assert.False(code.IsSettled);
        Assert.True(code.TryTakeMethod(out var reached));
        Assert.Equal(Main, reached);
        Assert.False(code.TryTakeMethod(out _));
        var method = new ValueFlowMethod(Body(Main, [], Op(CilOperation.Return)), new([]), new bool[1]);
        code.Enter(method);
        code.Start(method, 0);
        Assert.False(code.IsSettled);
        Assert.True(code.TryTakeBlock(out var block));
        Assert.Equal((method, 0, 0), block);
        Assert.False(code.TryTakeBlock(out _));
        code.Continue(method, 0, 1);
        Assert.True(code.TryTakeBlock(out block));
        Assert.Equal((method, 0, 1), block);
        Assert.Equal([method], code.Methods);
    }

    // What waits for a type runs once when it is made, and at once for one no body makes.
    [Fact]
    public void WhatWaitsForATypeRunsWhenItIsMade()
    {
        var types = new ReceiverTypes(new HashSet<CliTypeIdentity> { Node });
        var ran = new List<string>();
        types.WhenMade(Leaf, () => ran.Add("not makeable"));
        types.WhenMade(Node, () => ran.Add("first"));
        types.WhenMade(Node, () => ran.Add("second"));
        Assert.Equal(["not makeable"], ran);
        types.Make(Node);
        types.Make(Node);
        types.WhenMade(Node, () => ran.Add("made"));
        Assert.Equal(["not makeable", "first", "second", "made"], ran);
    }

    [Fact]
    public void AClassConstructorStartsOnce()
    {
        var code = new RunningCode();
        var starter = new ClassConstructorStarter([Main], code);
        starter.Start(Node);
        Assert.True(code.IsSettled);
        starter.Start(Main.DeclaringType);
        Assert.True(code.TryTakeMethod(out _));
        starter.Start(Main.DeclaringType);
        Assert.True(code.IsSettled);
        Assert.Throws<ArgumentNullException>("constructors", () => new ClassConstructorStarter(null!, code));
        Assert.Throws<ArgumentNullException>("code", () => new ClassConstructorStarter([], null!));
    }

    [Fact]
    public void AStructOrAnotherInstructionMakesNoReceiver()
    {
        var pair = CliTypeIdentity.Named(new("Values"), "Test", "Pair", true);
        var body = Body(Main, [], Number(1), With(CilOperation.NewObject, Make), Op(CilOperation.Pop),
            With(CilOperation.NewObject, Method(60, ".ctor", pair, false, NoResult)), Op(CilOperation.Pop), Op(CilOperation.Return));
        Assert.Equal([Node], new MakeableTypeFinder(new Calls()).Find([body]));
    }

    [Fact]
    public void AnEdgeWaitsForEveryGate()
    {
        var graph = new ValueFlowGraph();
        var (first, second, target) = (NodeOf(KindField), NodeOf(StaticKind), NodeOf(NumberField));
        new EdgeOpener(graph).Open(new(ValueSource.Constant(ValueSet.Of(7)), target)
        {
            Gates = [new(ValueSource.Of(first), ValueSet.Of(1)), new(ValueSource.Of(second), ValueSet.Of(1))],
        });
        graph.Connect(ValueSource.Constant(ValueSet.Of(1)), second);
        graph.Propagate();
        Assert.True(graph.Values(target).IsEmpty);
        graph.Connect(ValueSource.Constant(ValueSet.Of(1)), first);
        graph.Propagate();
        Assert.Equal(ValueSet.Of(7), graph.Values(target));
    }
}
