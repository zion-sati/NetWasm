// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

public sealed class ElementAddressBoundsFinderTests
{
    private static readonly CilInstruction Data = Call(RuntimeIntrinsic.GetArrayDataReference, UInt64Type, CliValueKind.ManagedReference);
    private static readonly CilInstruction Add = Call(RuntimeIntrinsic.UnsafeAdd, UInt64Type, Address, Int);
    private readonly Bounds _bounds = new();

    [Fact]
    public void ABodyThatOffsetsAnArraysDataAsksAtEachUnsafeAdd()
    {
        Assert.Same(_bounds.Answer, Find(Data, Add, Op(CilOperation.Nop), Add));
        Assert.Equal([1, 3], _bounds.Asked!.Order());
    }

    [Fact]
    public void ABodyWithoutBothIsNotAsked()
    {
        Assert.Empty(Find(Data));
        Assert.Empty(Find(Add));
        Assert.Null(_bounds.Asked);
    }

    [Fact]
    public void AFlowIsRequired() =>
        Assert.Throws<ArgumentNullException>("controlFlow", () => new ElementAddressBoundsFinder(new IntrinsicCalls(), _bounds).Find(null!));

    private IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Find(params CilInstruction[] code) =>
        new ElementAddressBoundsFinder(new IntrinsicCalls(), _bounds).Find(Flow([.. code, Op(CilOperation.Return)]));

    private sealed class Bounds : IArrayIndexBoundsAnalysis
    {
        public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Answer { get; } = new Dictionary<int, ImmutableHashSet<ArrayIndexBound>>();

        public IReadOnlySet<int>? Asked { get; private set; }

        public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> BoundsAt(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> offsets)
        {
            Asked = offsets;
            return Answer;
        }
    }
}
