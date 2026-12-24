// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;

namespace NetWasm.Compiler.Wasm.Tests;

// The slots array accesses read, followed along one block's stack, through a loop version's marks.
public sealed class ArrayAccessOriginCollectorTests
{
    private static readonly AssemblyIdentity Assembly = new("array-access-origin-tests");
    private static readonly ArrayReferenceSlot Col = new(false, 0);
    private static readonly ArrayReferenceSlot X = new(false, 1);

    // a[InBoundsIndex.Of(3, a)]: the mark returns its index, and the array under it is still a's.
    [Fact]
    public void AMarkedAccessReadsItsSlotsArray()
    {
        var accesses = new ArrayAccessOriginCollector(new Marks(2)).Collect(Method(
            (Load(0), []),
            (new(0, 0, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), [Ref]),
            (Load(0), [Ref, I4]),
            (Call, [Ref, I4, Ref]),
            (Element, [Ref, I4])), [Col, X]);

        Assert.Equal([KeyValuePair.Create(4, Col)], accesses);
    }

    // x[InBoundsIndex.Of(col[InBoundsIndex.Of(i, col)], x)]: x waits under the inner access and its mark.
    [Fact]
    public void AnArrayBelowAMarkedAccessKeepsItsSlot()
    {
        var accesses = new ArrayAccessOriginCollector(new Marks(2)).Collect(Method(
            (Load(1), []),
            (Load(0), [Ref]),
            (new(0, 0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Ref, Ref]),
            (Load(0), [Ref, Ref, I4]),
            (Call, [Ref, Ref, I4, Ref]),
            (Element, [Ref, Ref, I4]),
            (Load(1), [Ref, I4]),
            (Call, [Ref, I4, Ref]),
            (Element, [Ref, I4])), [Col, X]);

        Assert.Equal([KeyValuePair.Create(5, Col), KeyValuePair.Create(8, X)], accesses.OrderBy(access => access.Key));
    }

    // A mark of one argument returns it: NonZeroAddress.Of(a).Length reads a's.
    [Fact]
    public void AMarkReturnsItsFirstArgumentsSlot()
    {
        var accesses = new ArrayAccessOriginCollector(new Marks(1)).Collect(Method(
            (Load(1), []),
            (Call, [Ref]),
            (new(0, 0, CilOperation.LoadArrayLength, new CilOperand.None()), [Ref])), [Col, X]);

        Assert.Equal([KeyValuePair.Create(2, X)], accesses);
    }

    // Any other call ends what the walk knows of the stack under it.
    [Fact]
    public void AnyOtherCallEndsTheWalksKnowledge()
    {
        var accesses = new ArrayAccessOriginCollector(new Marks(0)).Collect(Method(
            (Load(1), []),
            (Load(0), [Ref]),
            (new(0, 0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Ref, Ref]),
            (Load(0), [Ref, Ref, I4]),
            (Call, [Ref, Ref, I4, Ref]),
            (Element, [Ref, Ref, I4]),
            (Load(1), [Ref, I4]),
            (Call, [Ref, I4, Ref]),
            (Element, [Ref, I4])), [Col, X]);

        Assert.Empty(accesses);
    }

    [Fact]
    public void RejectsWhatItCannotRead()
    {
        Assert.Throws<ArgumentNullException>(() => new ArrayAccessOriginCollector(null!));
        var collector = new ArrayAccessOriginCollector(new Marks(0));
        Assert.Throws<ArgumentNullException>(() => collector.Collect(null!, []));
        Assert.Throws<ArgumentNullException>(() => collector.Collect(Method((Load(0), [])), null!));
    }

    private const CliValueKind Ref = CliValueKind.ManagedReference;
    private const CliValueKind I4 = CliValueKind.I4;
    private static readonly CilInstruction Call = new(0, 0, CilOperation.Call, new CilOperand.Entity(new(Assembly, 0x06000002)));
    private static readonly CilInstruction Element = new(0, 0, CilOperation.LoadArrayElement, new CilOperand.None());

    private static CilInstruction Load(int local) => new(0, 0, CilOperation.LoadLocal, new CilOperand.Index(local));

    // One block running the instructions, each with the stack it starts on.
    private static StructuredMethod Method(params (CilInstruction Instruction, CliValueKind[] Stack)[] steps)
    {
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001),
            "Body", true, MethodSignatureModel.Create(CliValueKind.F8), 1);
        var array = CliTypeIdentity.SzArray(CliTypeIdentity.FromStackKind(CliValueKind.I4));
        var instructions = steps.Select((step, index) => step.Instruction with { Offset = index, NextOffset = index + 1 })
            .ToImmutableArray();
        return new(new(definition, null, 1, [Ref, Ref], [array, array], instructions), new(0),
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty
                .Add(new(0), new(new(0), 0, instructions, [], new StructuredFallthroughExit(null)) { EndOffset = steps.Length }),
            new([new StructuredCode(new(new(0), StructuredBlockRole.Owner))]), [], [],
            steps.Select((step, index) => (step, index))
                .ToImmutableDictionary(pair => pair.index, pair => pair.step.Stack.ToImmutableArray()));
    }

    // Every call is a mark of the given number of arguments; 0 makes none a mark.
    private sealed class Marks(int arguments) : IVersionMarkReader
    {
        public int Read(CilInstruction instruction) =>
            instruction.Operation == CilOperation.Call ? arguments : 0;
    }
}
