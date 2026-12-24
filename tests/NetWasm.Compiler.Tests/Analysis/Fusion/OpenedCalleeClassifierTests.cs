// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class OpenedCalleeClassifierTests
{
    private static readonly MethodInstanceModel Enumerator = Returning(CliValueKind.ManagedReference, isStatic: false);
    private static readonly MethodInstanceModel Sum = Method(2, "Sum", isStatic: true, Other, Pair);
    private static readonly MethodInstanceModel Total = Method(3, "Total", isStatic: true, Other, Pair);
    private readonly Callees _callees = new();

    private static MethodInstanceModel Returning(CliValueKind returns, bool isStatic) => Method(1, "GetEnumerator", isStatic, Pair) is var method
        ? method with { Signature = method.Signature with { ReturnType = returns } }
        : throw new InvalidOperationException();

    private static ObjectArgumentUse Passed(MethodInstanceModel method) => new(ObjectArgumentUseKind.Passed, 0, new(1, method, 0));

    private bool Opens(MethodInstanceModel method) => new OpenedCalleeClassifier(_callees, _callees).Opens(new(3, method, 0), Pair);

    // Only a method called on the object, and only one that could give it back, whatever it does with the object.
    [Theory]
    [InlineData(false, 0, CliValueKind.ManagedReference, true)]
    [InlineData(true, 0, CliValueKind.ManagedReference, false)]
    [InlineData(false, 1, CliValueKind.ManagedReference, false)]
    [InlineData(false, 0, CliValueKind.I4, false)]
    [InlineData(false, 0, CliValueKind.Void, false)]
    public void TheObjectsOwnMethodThatReturnsAnObjectIsOpened(bool isStatic, int argument, CliValueKind returns, bool opens) =>
        Assert.Equal(opens, new OpenedCalleeClassifier(_callees, _callees).Opens(new(3, Returning(returns, isStatic), argument), Pair));

    [Fact]
    public void AMethodThatPassesTheObjectToOneThatOpensIsOpened()
    {
        _callees.Uses[Sum] = [new(ObjectArgumentUseKind.Looked, 0), Passed(Enumerator)];
        _callees.Uses[Total] = [Passed(Sum)];

        Assert.True(Opens(Sum));
        Assert.True(Opens(Total));
    }

    [Fact]
    public void AMethodThatPassesItToOneNotKnownIsNot()
    {
        _callees.Uses[Total] = [Passed(Enumerator), Passed(Sum)];

        Assert.False(Opens(Total));
    }

    [Fact]
    public void AMethodThatPassesItToOneWithASummaryIsOpened()
    {
        _callees.Uses[Total] = [Passed(Enumerator), Passed(Sum)];
        _callees.Summarized.Add(Sum);

        Assert.True(Opens(Total));
    }

    // Its calls would never all be inlined.
    [Fact]
    public void AMethodThatReachesItselfIsNot()
    {
        _callees.Uses[Sum] = [Passed(Total)];
        _callees.Uses[Total] = [Passed(Enumerator), Passed(Sum)];

        Assert.False(Opens(Sum));
    }

    [Fact]
    public void AnAnswerIsKept()
    {
        _callees.Uses[Sum] = [Passed(Enumerator)];
        var classifier = new OpenedCalleeClassifier(_callees, _callees);

        Assert.True(classifier.Opens(new(3, Sum, 0), Pair));
        Assert.True(classifier.Opens(new(4, Sum, 0), Pair));
        Assert.Equal(1, _callees.Reads);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new OpenedCalleeClassifier(null!, _callees));
        Assert.Throws<ArgumentNullException>(() => new OpenedCalleeClassifier(_callees, null!));
        Assert.Throws<ArgumentNullException>(() => new OpenedCalleeClassifier(_callees, _callees).Opens(new(3, Sum, 0), null!));
    }

    private sealed class Callees : IObjectArgumentUseReader, IParameterUseSummarizer
    {
        public Dictionary<MethodInstanceModel, ImmutableArray<ObjectArgumentUse>> Uses { get; } = [];

        public HashSet<MethodInstanceModel> Summarized { get; } = [];

        public int Reads { get; private set; }

        public ImmutableArray<ObjectArgumentUse> Read(MethodInstanceModel method, int argument, CliTypeIdentity exactType)
        {
            Reads++;
            return Uses.GetValueOrDefault(method);
        }

        public ParameterUseSummary? Summarize(MethodInstanceModel callee, int argument, CliTypeIdentity exactType) =>
            Summarized.Contains(callee) ? new(false, []) : null;
    }
}
