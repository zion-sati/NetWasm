// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Tests.FieldArguments;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// A struct temporary built field by field and passed whole to a call that takes it by its fields lives in lanes the call
// pushes. The lanes are read at the call, so the value the whole load read must be what they hold then: a store to the
// temporary between its whole load and the call keeps it out of lanes (`F(t, Reset(ref t))` with Reset inlined).
public sealed class ArgumentLanesTests
{
    private static readonly AssemblyIdentity Assembly = new("Program");
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "", "Pair", isValueType: true);
    private static readonly CliTypeIdentity Float32 = CliTypeIdentity.Primitive("f4", CliValueKind.F4);
    private static readonly StructResultShape PairShape = new(Pair, [new StructResultField(0, 4, Float32, CliValueKind.F4)], 4);

    // ldloca T; initobj; ldloca T; ldc.r4 2; stfld; ldloc T; ldc.r4 1; call F(Pair, float).
    [Fact]
    public void ATemporaryBuiltAndPassedWholeLivesInLanes()
    {
        var plan = Find(
        [
            I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), I(1, CilOperation.InitializeObject),
            I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), I(3, CilOperation.LoadFloat32),
            I(4, CilOperation.StoreField),
            I(5, CilOperation.LoadLocal, new CilOperand.Index(0)), I(6, CilOperation.LoadFloat32), Call(7),
        ],
        [
            [], [CliValueKind.ManagedAddress], [], [CliValueKind.ManagedAddress], [CliValueKind.ManagedAddress, CliValueKind.F4],
            [], [CliValueKind.ValueType], [CliValueKind.ValueType, CliValueKind.F4],
        ]);

        Assert.Equal([0], plan.Locals.Keys);
        Assert.Equal(ImmutableDictionary<int, int>.Empty.Add(5, 0), plan.WholeLoads);
        Assert.Equal(ImmutableDictionary<int, (int, int)>.Empty.Add(4, (0, 0)), plan.Stores);
    }

    // ldloca T; initobj; ldloca T; ldc.r4 2; stfld; ldloc T; ldloca T; ldc.r4 0; stfld; ldc.r4 1; call F(Pair, float): the
    // call must see 2, the value the whole load read, not the 0 stored after it.
    [Fact]
    public void ATemporaryStoredAfterItsWholeLoadStaysOutOfLanes()
    {
        var plan = Find(
        [
            I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), I(1, CilOperation.InitializeObject),
            I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), I(3, CilOperation.LoadFloat32),
            I(4, CilOperation.StoreField),
            I(5, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(6, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), I(7, CilOperation.LoadFloat32),
            I(8, CilOperation.StoreField),
            I(9, CilOperation.LoadFloat32), Call(10),
        ],
        [
            [], [CliValueKind.ManagedAddress], [], [CliValueKind.ManagedAddress], [CliValueKind.ManagedAddress, CliValueKind.F4],
            [], [CliValueKind.ValueType], [CliValueKind.ValueType, CliValueKind.ManagedAddress],
            [CliValueKind.ValueType, CliValueKind.ManagedAddress, CliValueKind.F4], [CliValueKind.ValueType],
            [CliValueKind.ValueType, CliValueKind.F4],
        ]);

        Assert.Empty(plan.Locals);
    }

    private static ArgumentLanePlan Find(ImmutableArray<CilInstruction> instructions, ImmutableArray<ImmutableArray<CliValueKind>> stacks)
    {
        var method = Method(instructions, stacks);
        var preservation = new LanePreservationClassifier();
        return new ArgumentLaneFinder(new Pairs(), new CallsThatHaveBodies(true), new ArgumentProducerFinder(preservation),
            new TemporaryLanePlanner(new FirstField(), preservation)).Find(method, new LocalReferenceReader().Read(method), new HashSet<int>());
    }

    private sealed class Pairs : IStructResultClassifier
    {
        public StructResultShape? Classify(CliTypeIdentity type) => type == Pair ? PairShape : null;
    }

    private sealed class FirstField : IInstanceFieldPlaceReader
    {
        public InstanceFieldPlace? Read(CilInstruction instruction) => new(0, 4, Float32);
    }

    private static CilInstruction Call(int offset)
    {
        var signature = new MethodSignatureModel(Float32, [Pair, Float32]);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000002), "F", true, signature, 1);
        return I(offset, CilOperation.Call,
            new CilOperand.MethodInstance(new(definition, CliTypeIdentity.Named(Assembly, "", "Owner", isValueType: false), [], signature)));
    }

    // One block of these instructions, each entered with the given stack, ending in a return of the call's result.
    private static StructuredMethod Method(ImmutableArray<CilInstruction> instructions, ImmutableArray<ImmutableArray<CliValueKind>> stacks)
    {
        var ret = I(instructions[^1].Offset + 1, CilOperation.Return);
        var definition = new MethodDefinitionModel(EntryKey, TypeKey, "Run", true, new MethodSignatureModel(Float32, []), 1);
        var block = new StructuredBlockDefinition(new(0), 0, instructions, [], new StructuredTerminalExit(ret)) { EndOffset = ret.Offset + 1 };
        var entries = instructions.Select((instruction, index) => (instruction.Offset, Stack: stacks[index]))
            .Append((ret.Offset, Stack: ImmutableArray.Create(CliValueKind.F4)))
            .ToImmutableDictionary(pair => pair.Offset, pair => pair.Stack);
        return new StructuredMethod(new(definition, null, 2, [CliValueKind.ValueType], [Pair], [.. instructions, ret]), new(0),
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty.Add(block.Id, block), StructuredSequence.Empty, [], [], [])
        {
            InstructionEntryStacks = entries,
        };
    }
}
