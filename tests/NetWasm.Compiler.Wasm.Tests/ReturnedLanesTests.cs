// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// A local returned through its fields' lanes takes every access through its address as a lane's, with nothing between
// that could collect or take the lanes. (The local kept in the caller's return buffer: ReturnBufferLocalFinderTests.)
public sealed class ReturnedLanesTests
{
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(new AssemblyIdentity("Program"), "", "Pair", isValueType: true);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly StructResultShape PairShape = new(Pair, [new StructResultField(0, 4, Int32, CliValueKind.I4)], 4);

    // ldloca V; initobj; ldloca V; ldc.i4 7; stfld; ldloca V; ldfld; pop; ldloc V; ret: the store and the load are lane
    // 0's.
    [Fact]
    public void ALocalReturnedThroughItsLanesTakesItsFieldStoresAndLoadsAsTheLanes()
    {
        ImmutableArray<CilInstruction> instructions =
        [
            I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), I(1, CilOperation.InitializeObject),
            I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), I(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(7)),
            I(4, CilOperation.StoreField), I(5, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), I(6, CilOperation.LoadField),
            I(7, CilOperation.Pop), I(8, CilOperation.LoadLocal, new CilOperand.Index(0)),
        ];
        ImmutableArray<ImmutableArray<CliValueKind>> stacks =
        [
            [], [CliValueKind.ManagedAddress], [], [CliValueKind.ManagedAddress], [CliValueKind.ManagedAddress, CliValueKind.I4], [],
            [CliValueKind.ManagedAddress], [CliValueKind.I4], [],
        ];

        var plan = Find(Method(instructions, stacks));

        Assert.NotNull(plan);
        Assert.Equal([0], plan.Locals);
        Assert.Equal([8], plan.WholeLoads);
        Assert.Equal([9], plan.Returns);
        Assert.Equal([0, 2, 5], plan.Addresses.Order());
        Assert.Equal(ImmutableDictionary<int, int>.Empty.Add(4, 0), plan.Stores);
        Assert.Equal(ImmutableDictionary<int, int>.Empty.Add(6, 0), plan.Loads);
        Assert.Equal([1], plan.Clears);
    }

    // ldloca V; initobj; call; ldloc V; ret: the call could collect while the lanes hold the value.
    [Fact]
    public void ALocalWithACallBeforeItsReturnKeepsNoLanes()
    {
        ImmutableArray<CilInstruction> instructions =
        [
            I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), I(1, CilOperation.InitializeObject), I(2, CilOperation.Call),
            I(3, CilOperation.LoadLocal, new CilOperand.Index(0)),
        ];

        Assert.Null(Find(Method(instructions, [[], [CliValueKind.ManagedAddress], [], []])));
    }

    // One block of these instructions, each entered with the given stack, that returns a Pair (the return, right after the
    // last of them, entered with one value type).
    private static StructuredMethod Method(ImmutableArray<CilInstruction> instructions, ImmutableArray<ImmutableArray<CliValueKind>> stacks)
    {
        var ret = I(instructions[^1].Offset + 1, CilOperation.Return);
        var definition = new MethodDefinitionModel(EntryKey, TypeKey, "Make", true, new MethodSignatureModel(Pair, []), 1);
        var block = new StructuredBlockDefinition(new(0), 0, instructions, [], new StructuredTerminalExit(ret)) { EndOffset = ret.Offset + 1 };
        var entries = instructions.Select((instruction, index) => (instruction.Offset, Stack: stacks[index]))
            .Append((ret.Offset, Stack: ImmutableArray.Create(CliValueKind.ValueType)))
            .ToImmutableDictionary(pair => pair.Offset, pair => pair.Stack);
        return new StructuredMethod(new(definition, null, 2, [CliValueKind.ValueType], [Pair], [.. instructions, ret]), new(0),
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty.Add(block.Id, block), StructuredSequence.Empty, [], [], [])
        {
            InstructionEntryStacks = entries,
        };
    }

    private static ReturnLanePlan? Find(StructuredMethod method) =>
        new ReturnedLaneFinder(new ReturnedLaneAccessPlanner(new LaneAccessReader(new FirstField()), new LanePreservationClassifier()))
            .Find(method, PairShape, new LocalReferenceReader().Read(method), new HashSet<int>());

    private sealed class FirstField : IInstanceFieldPlaceReader
    {
        public InstanceFieldPlace? Read(CilInstruction instruction) => new(0, 4, Int32);
    }
}
