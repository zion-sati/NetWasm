// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.BodyWalks;

public sealed class TypeTestStepTests
{
    private static readonly FieldInstanceModel Found = Field(9, Node, "Found", Node, isStatic: true);
    private static readonly MethodInstanceModel Find = Method(40, "Find", Program, true, NoResult, Node);

    // `if (node is Leaf) Found = node;`: only an object gets there.
    [Fact]
    public void WhatPassedTheTestIsNotNull() =>
        Assert.Equal("{1}", Stored(To(CilOperation.BranchIfFalse, 5)));

    // `if (node is Leaf leaf) Found = node;`
    [Fact]
    public void TheTestOfTheLocalThatHoldsTheAnswerSaysAsMuch() =>
        Assert.Equal("{1}", Stored(At(CilOperation.StoreLocal, 0), At(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfFalse, 7)));

    // `if (node is not Leaf) Found = node;`: null fails the test, and so may an object.
    [Fact]
    public void WhatFailedTheTestIsAnyValue() =>
        Assert.Equal("{0-1}", Stored(To(CilOperation.BranchIfTrue, 5)));

    // Another value stored in the argument's place since the test is not the one tested.
    [Fact]
    public void AValueStoredSinceTheTestIsNotTheOneTested() =>
        Assert.Equal("{0}", Stored(Op(CilOperation.LoadNull), At(CilOperation.StoreArgument, 0), To(CilOperation.BranchIfFalse, 7)));

    // What reaches the field where Find(node) tests node for Leaf, runs the code given and falls into the store.
    private static string Stored(params CilInstruction[] test)
    {
        var body = Body(Find, [Leaf], [At(CilOperation.LoadArgument, 0), With(CilOperation.IsInstance, Leaf), .. test,
            At(CilOperation.LoadArgument, 0), With(CilOperation.StoreStaticField, Found), Op(CilOperation.Return)]);
        var summarizer = Summarizers().Create(Types(followsReferences: true), Lookups.Of(ImmutableDictionary<string, ManagedMethodBody>.Empty),
            new Sites([]), NoClasses, followsReferences: true);
        return Flow(body, summarizer, (ValueNodeKey.Parameter(Find, 0), new ValueSet(3, false))).Values(NodeOf(Found)).ToString();
    }
}
