// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Tests;

// `static int Read(Pair p) => p.A;` reads its argument in place when the field its address goes to names a lane of
// the argument's fields; a load the lane resolver cannot place (ldfld of a static field, which only hand-written IL
// does) leaves the argument a frame copy. `var copy = p;` stores it in place into a value local of its type in the
// frame. StructConventionDifferentialTests covers what C# programs reach.
public sealed class FieldArgumentPlannerComposedTests
{
    private static readonly AssemblyIdentity Assembly = new("FieldArgumentPlannerUnitTests");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Test", "Pair", isValueType: true);
    private static readonly FieldInstanceModel A =
        new(new(new(Assembly, 0x04000001), new(Assembly, 0x02000001), "A", CliValueKind.I4, false), Pair, Int32);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnArgumentWhoseFieldLoadHasALaneIsReadInPlace(bool resolves)
    {
        var signature = new MethodSignatureModel(Int32, [Pair]);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000002), "Read", true, signature, 1);
        var planner = FieldArgumentPlannerFactory.Create(new Shapes(), new Lanes(resolves), new NoBodies(), new WholeStoreTypeReader(new Lanes(resolves), new NoOperands()));

        var plan = planner.Plan(Read(definition), definition, signature, returnShape: null, laneLocals: new HashSet<int>(), ownedStores: new HashSet<int>());

        if (resolves)
        {
            Assert.Empty(plan.Copied);
            Assert.True(plan.InPlace.ContainsKey(0));
            Assert.Equal((0, CliValueKind.I4), plan.FieldLoads[1]);
        }
        else
        {
            Assert.True(plan.Copied.ContainsKey(0));
            Assert.Empty(plan.InPlace);
            Assert.Empty(plan.FieldLoads);
        }
    }

    // ldarg.0; stloc.0 (nops between); ldloca.0; ldfld A; ret: the store writes the parameters into the local's frame
    // copy, unless the local is in lanes, of another type, or the method has filters, which keep a frame copy.
    [Theory]
    [InlineData("frame", true)]
    [InlineData("lanes", false)]
    [InlineData("other type", false)]
    [InlineData("filters", false)]
    [InlineData("no store", false)]
    public void AnArgumentStoredWholeIntoAFrameLocalIsReadInPlace(string local, bool stored)
    {
        var signature = new MethodSignatureModel(Int32, [Pair]);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000002), "Copy", true, signature, 1);
        var planner = FieldArgumentPlannerFactory.Create(new Shapes(), new Lanes(true), new NoBodies(), new WholeStoreTypeReader(new Lanes(true), new NoOperands()));
        var method = Copy(definition, local == "other type" ? Int32 : Pair, local == "no store");
        if (local == "filters")
        {
            var group = new StructuredExceptionGroup(new(0), null, 0, 1, [], [new StructuredExceptionClause(
                CilExceptionRegionKind.Filter, 1, 1, null, 1, StructuredSequence.Empty, StructuredSequence.Empty)
            {
                HandlerBlock = new(0),
            }], [], null, null);
            method = method with { ExceptionGroups = method.ExceptionGroups.Add(group.Id, group) };
        }

        var plan = planner.Plan(method, definition, signature, returnShape: null,
            laneLocals: local == "lanes" ? new HashSet<int> { 0 } : new HashSet<int>(), ownedStores: new HashSet<int>());

        Assert.Equal(stored, plan.InPlace.ContainsKey(0));
        Assert.Equal(!stored, plan.Copied.ContainsKey(0));
        Assert.Equal(stored ? [new KeyValuePair<int, int>(2, 0)] : [], plan.Stored);
        Assert.Equal(stored, plan.ForwardedLoads.Contains(0));
    }

    [Fact]
    public void RejectsMissingLocalsAndStores()
    {
        var signature = new MethodSignatureModel(Int32, [Pair]);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000002), "Read", true, signature, 1);
        var planner = FieldArgumentPlannerFactory.Create(new Shapes(), new Lanes(true), new NoBodies(), new WholeStoreTypeReader(new Lanes(true), new NoOperands()));

        Assert.Throws<ArgumentNullException>(() => planner.Plan(Read(definition), definition, signature, null, null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(Read(definition), definition, signature, null, new HashSet<int>(), null!));
    }

    // ldarg.0; nop; stloc.0; ldloca.0; ldfld A; ret, in one block, with a local of the given type; or, without the
    // store, ldarg.0; pop; ldc.i4.0; ret.
    private static StructuredMethod Copy(MethodDefinitionModel definition, CliTypeIdentity localType, bool noStore)
    {
        ImmutableArray<CilInstruction> instructions = noStore
            ?
            [
                new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(1, 2, CilOperation.Pop, new CilOperand.None()),
                new(2, 3, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                new(3, 4, CilOperation.Nop, new CilOperand.None()),
                new(4, 5, CilOperation.Nop, new CilOperand.None()),
                new(5, 6, CilOperation.Return, new CilOperand.None()),
            ]
            :
            [
                new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(1, 2, CilOperation.Nop, new CilOperand.None()),
                new(2, 3, CilOperation.StoreLocal, new CilOperand.Index(0)),
                new(3, 4, CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
                new(4, 5, CilOperation.LoadField, new CilOperand.FieldInstance(A)),
                new(5, 6, CilOperation.Return, new CilOperand.None()),
            ];
        var id = new StructuredBlockId(0);
        var block = new StructuredBlockDefinition(id, 0, instructions[..5], [], new StructuredTerminalExit(instructions[5]))
        {
            EndOffset = 6,
        };
        return new(
            new StructuredMethodHeader(definition, null, 1, [CliValueKind.ValueType], [localType], instructions),
            id,
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty.Add(id, block),
            new StructuredSequence([new StructuredCode(new(id, StructuredBlockRole.Owner))]),
            [],
            ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);
    }

    // ldarga.0; ldfld A; ret, in one block.
    private static StructuredMethod Read(MethodDefinitionModel definition)
    {
        ImmutableArray<CilInstruction> instructions =
        [
            new(0, 1, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
            new(1, 2, CilOperation.LoadField, new CilOperand.FieldInstance(A)),
            new(2, 3, CilOperation.Return, new CilOperand.None()),
        ];
        var id = new StructuredBlockId(0);
        var block = new StructuredBlockDefinition(id, 0, instructions[..2], [], new StructuredTerminalExit(instructions[2]))
        {
            EndOffset = 3,
        };
        return new(
            new StructuredMethodHeader(definition, null, 1, [], [], instructions),
            id,
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty.Add(id, block),
            new StructuredSequence([new StructuredCode(new(id, StructuredBlockRole.Owner))]),
            [],
            ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty
                .Add(0, []).Add(1, [CliValueKind.ManagedAddress]).Add(2, [CliValueKind.I4]));
    }

    private sealed class NoOperands : ICilTypeOperandResolver
    {
        public CliTypeIdentity Resolve(CilInstruction instruction, MethodInstanceModel? methodInstance) => throw new NotSupportedException();
    }

    // Pair passes as its two int fields.
    private sealed class Shapes : IStructResultClassifier
    {
        public StructResultShape? Classify(CliTypeIdentity type) => type == Pair
            ? new(Pair, [new(0, 4, Int32, CliValueKind.I4), new(4, 4, Int32, CliValueKind.I4)], 8)
            : null;
    }

    private sealed class Lanes(bool resolves) : IInstanceFieldPlaceReader
    {
        public InstanceFieldPlace? Read(CilInstruction instruction) => resolves ? new(0, 4, Int32) : null;
    }

    private sealed class NoBodies : IStructConventionCallClassifier
    {
        public bool CallsBody(MethodInstanceModel called) => false;
    }
}
