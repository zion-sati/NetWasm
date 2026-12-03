// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Tests;

// `static int Read(Pair p) => p.A;` reads its argument in place when the field its address goes to names a lane of
// the argument's fields; a load the lane resolver cannot place (ldfld of a static field, which only hand-written IL
// does) leaves the argument a frame copy. StructConventionDifferentialTests covers what C# programs reach.
public sealed class FieldArgumentPlannerTests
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
        var planner = new FieldArgumentPlanner(new Shapes(), new Lanes(resolves), new NoBodies());

        var plan = planner.Plan(Read(definition), definition, signature, returnShape: null);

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

    // Pair passes as its two int fields.
    private sealed class Shapes : IStructResultClassifier
    {
        public StructResultShape? Classify(CliTypeIdentity type) => type == Pair
            ? new(Pair, [new(0, 4, Int32, CliValueKind.I4), new(4, 4, Int32, CliValueKind.I4)], 8)
            : null;
    }

    private sealed class Lanes(bool resolves) : IStructLaneFieldResolver
    {
        public (int Offset, CliTypeIdentity Type)? Resolve(CilInstruction instruction) => resolves ? (0, Int32) : null;
    }

    private sealed class NoBodies : IStructConventionCallClassifier
    {
        public bool CallsBody(MethodInstanceModel called) => false;
    }
}
