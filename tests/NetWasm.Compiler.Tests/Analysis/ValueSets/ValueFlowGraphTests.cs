// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets;

public sealed class ValueFlowGraphTests
{
    [Fact]
    public void AMethodsNodesAreItsOwn()
    {
        Assert.Equal((ValueNodeKind.Parameter, ValueFlowFixtures.Read.CanonicalName, 1, 0), Parts(ValueNodeKey.Parameter(ValueFlowFixtures.Read, 1)));
        Assert.Equal((ValueNodeKind.Return, ValueFlowFixtures.Read.CanonicalName, 0, 0), Parts(ValueNodeKey.Return(ValueFlowFixtures.Read)));

        static (ValueNodeKind, string, int, int) Parts(ValueNodeKey key) => (key.Kind, key.Owner, key.Index, key.Slot);
    }

    private readonly ValueFlowGraph _graph = new();

    [Fact]
    public void CarriesValuesRoundACycleOnce()
    {
        _graph.Connect(ValueSource.Of(Node(0)), Node(1));
        _graph.Connect(ValueSource.Of(Node(1)), Node(0));
        _graph.Connect(ValueSource.Constant(ValueSet.Of(4)), Node(0));
        _graph.Propagate();
        _graph.Connect(ValueSource.Constant(ValueSet.Of(6)), Node(1));
        _graph.Propagate();
        Assert.Equal("{4, 6}", _graph.Values(Node(0)).ToString());
        Assert.Equal("{4, 6}", _graph.Values(Node(1)).ToString());
        Assert.Equal((2, 2), (_graph.NodeCount, _graph.EdgeCount));
    }

    [Fact]
    public void AnEdgeCarriesItsValuesThroughItsTransform()
    {
        _graph.Connect(ValueSource.Constant(ValueSet.Below(8)), Node(0));
        _graph.Propagate();
        var source = ValueSource.Of(Node(0)).Then(ValueTransform.Subtract(2))!;
        _graph.Connect(source.Within(ValueSet.Of(3)), Node(1));
        _graph.Propagate();
        Assert.Equal("{3}", _graph.Values(Node(1)).ToString());
        Assert.True(_graph.Values(Node(9)).IsEmpty);
    }

    [Fact]
    public void KeepsTheFirstReasonAValueIsUnknown()
    {
        _graph.Connect(ValueSource.Constant(ValueSet.Of(1)), Node(0));
        _graph.Connect(ValueSource.Of(Node(0)), Node(1));
        _graph.Propagate();
        Assert.Null(_graph.Cause(Node(1)));
        Assert.Null(_graph.Cause(Node(9)));
        _graph.Connect(ValueSource.Any("first"), Node(0));
        _graph.Connect(ValueSource.Any("second"), Node(0));
        _graph.Propagate();
        Assert.True(_graph.Values(Node(1)).IsAll);
        Assert.Equal("first", _graph.Cause(Node(1)));
    }

    // A gate opens once, when the source first gives a value it takes: at once where it already does.
    [Fact]
    public void AGateOpensOnceWhenAValueItTakesArrives()
    {
        var opened = new List<string>();
        var difference = ValueSource.Of(Node(0)).Then(ValueTransform.Subtract(2))!;
        _graph.When(new(difference, ValueSet.Of(3)), () => opened.Add("three"));
        _graph.When(new(difference, ValueSet.Of(4)), () => opened.Add("four"));
        _graph.Connect(ValueSource.Constant(ValueSet.Of(5)), Node(0));
        Assert.Empty(opened);
        _graph.Propagate();
        Assert.Equal(["three"], opened);
        _graph.When(new(difference, ValueSet.Of(3)), () => opened.Add("late"));
        _graph.Connect(ValueSource.Constant(ValueSet.Of(6)), Node(0));
        _graph.Propagate();
        _graph.Connect(ValueSource.Constant(ValueSet.All), Node(0));
        _graph.Propagate();
        Assert.Equal(["three", "late", "four"], opened);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void AGateOnAConstantIsOpenOrStaysShut(int accepted, bool opens)
    {
        var opened = false;
        _graph.When(new(ValueSource.Constant(ValueSet.Of(1)), ValueSet.Of(accepted)), () => opened = true);
        _graph.Propagate();
        Assert.Equal(opens, opened);
    }

    [Fact]
    public void ASourceGivesItsNodesValuesThroughItsTransform()
    {
        var source = ValueSource.Of(Node(0)).Then(ValueTransform.Subtract(2))!.Within(ValueSet.Below(3));
        Assert.True(_graph.Values(source).IsEmpty);
        _graph.Connect(ValueSource.Constant(ValueSet.Below(8)), Node(0));
        Assert.Equal("{0-2}", _graph.Values(source).ToString());
        Assert.Equal("{7}", _graph.Values(ValueSource.Constant(ValueSet.Of(7))).ToString());
    }

    [Fact]
    public void OnlyASourceOfZeroAndOneIsBoolean()
    {
        Assert.True(ValueSource.Constant(ValueSet.Booleans).IsBoolean);
        Assert.False(ValueSource.Of(Node(0)).IsBoolean);
        Assert.True(ValueSource.Of(Node(0)).Then(ValueTransform.Test(new(ValueSet.Of(4), ValueSet.Of(4).Complement)))!.IsBoolean);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>("source", () => _graph.Connect(null!, Node(0)));
        Assert.Throws<ArgumentNullException>("source", () => _graph.Values((ValueSource)null!));
        Assert.Throws<ArgumentNullException>("gate", () => _graph.When(null!, () => { }));
        Assert.Throws<ArgumentNullException>("action", () => _graph.When(new(ValueSource.Any("x"), ValueSet.All), null!));
    }

    [Fact]
    public void ArithmeticOnATestIsNotFollowed()
    {
        var test = ValueSource.Of(Node(0)).Then(ValueTransform.Test(new(ValueSet.Of(1), ValueSet.Of(0))))!;
        Assert.Null(test.Then(ValueTransform.Subtract(3)));
    }

    private static ValueNodeKey Node(int index) => new(ValueNodeKind.Parameter, "m", index);
}
