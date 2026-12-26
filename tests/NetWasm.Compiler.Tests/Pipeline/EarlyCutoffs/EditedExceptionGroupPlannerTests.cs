// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EditedExceptionGroupPlannerTests
{
    private static readonly MethodInstanceModel New = Method(0x06000002);
    private static readonly MethodInstanceModel Other = Method(0x06000003);
    private static readonly EntityKey Overflow = new(App, 0x02000008);
    private static readonly EntityKey DivideByZero = new(App, 0x02000009);
    private static readonly PatchLedger Ledger = new(101, 200, 1, 10, 20);

    // The table is aligned, and holds each clause's type ID in order.
    [Fact]
    public void ANewMethodsClausesGetATable()
    {
        var planned = Plan(Ledger, (New, [Catch(Overflow), Catch(DivideByZero)]));

        Assert.Equal([new DataSegment(104, [8, 0, 0, 0, 9, 0, 0, 0])], planned.Added, SameSegment);
        Assert.Equal(new(104, 2, false), Assert.Single(planned.Groups).Value);
        Assert.Equal(New.Definition.Key, planned.Groups[0].Key.Method);
        Assert.Equal(112, planned.Ledger!.NextAddress);
        var table = Assert.Single(planned.Ledger.ClauseTables);
        Assert.Equal(104, table.Address);
        Assert.Equal([8, 9], table.TypeIds);
    }

    [Fact]
    public void AnInstantiatedTypesClauseTakesTheInstantiationsId()
    {
        var clause = Catch(Overflow) with { CatchTypeIdentity = CliTypeIdentity.Named(App, "", "Unit", false) };

        Assert.Equal(new DataSegment(104, [77, 0, 0, 0]), Assert.Single(Plan(Ledger, (New, [clause])).Added), SameSegment);
    }

    // Clauses that catch the same share a table, of this edit or an earlier one.
    [Fact]
    public void ATableIsAddedOnce()
    {
        var first = Plan(Ledger, (New, [Catch(Overflow)]), (Other, [Catch(Overflow)]));
        Assert.Single(first.Added);
        Assert.Equal([104, 104], first.Groups.Select(static group => group.Value.Address.Value));

        var second = Plan(first.Ledger, (New, [Catch(Overflow)]), (Other, [Catch(DivideByZero)]));
        Assert.Equal([104, 108], second.Groups.Select(static group => group.Value.Address.Value).Order());
        Assert.Equal(108, Assert.Single(second.Added).Address);
    }

    [Fact]
    public void AGroupThatOnlyCleansUpNeedsNone()
    {
        var planned = Plan(Ledger, (New, [new(CilExceptionRegionKind.Finally, 0, 2, 2, 1, null, null)]));

        Assert.Empty(planned.Added);
        Assert.Equal(default, Assert.Single(planned.Groups).Value);
        Assert.Same(Ledger, planned.Ledger);
    }

    [Fact]
    public void AMethodWithoutHandlersNeedsNothing() => Assert.Empty(Plan(Ledger, (New, [])).Groups);

    [Fact]
    public void WhatOnlyAFullCompileMakesIsNamed()
    {
        Assert.Equal($"{New.CanonicalName} has an exception filter", Obstacle(Ledger, filtered: true));
        Assert.Equal("the room for the static data of edits is full", Obstacle(Ledger with { EndAddress = 107 }));
        Assert.Equal($"{New.CanonicalName} has no unit to compare its exception groups with", Obstacle(Ledger, appended: false));
        Assert.Equal($"{New.CanonicalName} changed its exception groups", Obstacle(null));
        Assert.Equal(108, Plan(Ledger with { EndAddress = 108 }, (New, [Catch(Overflow)])).Ledger!.NextAddress);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var planner = Planner(false);
        var written = Written(Edited());
        var lowering = Lowering();

        Assert.Throws<ArgumentNullException>("written", () => planner.Plan(null!, lowering, UnitStore.Empty, new Types(), Ledger));
        Assert.Throws<ArgumentNullException>("lowering", () => planner.Plan(written, null!, UnitStore.Empty, new Types(), Ledger));
        Assert.Throws<ArgumentNullException>("store", () => planner.Plan(written, lowering, null!, new Types(), Ledger));
        Assert.Throws<ArgumentNullException>("types", () => planner.Plan(written, lowering, UnitStore.Empty, null!, Ledger));
        Assert.Throws<ArgumentNullException>("descriptions", () => new EditedExceptionGroupPlanner(null!, new StructuredExceptionGroupKeyFactory()));
        Assert.Throws<ArgumentNullException>("keys", () => new EditedExceptionGroupPlanner(new Descriptions(false), null!));
    }

    private static bool SameSegment(DataSegment expected, DataSegment actual) =>
        expected.Address == actual.Address && expected.Data.SequenceEqual(actual.Data);

    private static CilExceptionRegion Catch(EntityKey type) => new(CilExceptionRegionKind.Catch, 0, 2, 2, 2, type, null);

    // try { nop; leave } handlers of two instructions each; ret, or a finally's endfinally.
    private static ManagedMethodBody Body(MethodInstanceModel method, CilExceptionRegion[] regions)
    {
        static CilInstruction At(int offset, CilOperation operation, CilOperand? operand = null) => new(offset, offset + 1, operation, operand ?? new CilOperand.None());
        var catches = regions.Count(static region => region.Kind == CilExceptionRegionKind.Catch);
        var end = regions.Length == 0 ? 0 : catches == 0 ? 3 : 2 + 2 * catches;
        var instructions = new List<CilInstruction>();
        if (regions.Length > 0) instructions.AddRange([At(0, CilOperation.Nop), At(1, CilOperation.Leave, new CilOperand.BranchTarget(end))]);
        if (regions.Length > 0 && catches == 0) instructions.Add(At(2, CilOperation.EndFinally));
        for (var index = 0; index < catches; index++)
        {
            regions[index] = regions[index] with { HandlerOffset = 2 + 2 * index };
            instructions.AddRange([At(2 + 2 * index, CilOperation.Pop), At(3 + 2 * index, CilOperation.Leave, new CilOperand.BranchTarget(end))]);
        }
        instructions.Add(At(end, CilOperation.Return));
        return ValidationTestData.ManagedMethodBody(instructions, method.Definition, method, [.. regions]);
    }

    private static EditedExceptionGroupPlanner Planner(bool filtered) => new(new Descriptions(filtered), new StructuredExceptionGroupKeyFactory());

    private static WasmMethodLoweringResult Lowering(params ManagedMethodBody[] bodies)
    {
        var lowerer = new WasmMethodLowerer(new ValidatedStructuredMethodBuilderFactory());
        return new(bodies.ToImmutableDictionary(static body => body.Method.Definition.Key, body => lowerer.Lower(body)),
            ImmutableDictionary<string, StructuredMethod>.Empty);
    }

    private static EditedExceptionGroups Plan(PatchLedger? ledger, params (MethodInstanceModel Method, CilExceptionRegion[] Regions)[] methods)
    {
        var bodies = methods.Select(static method => Body(method.Method, method.Regions)).ToArray();
        Assert.True(Planner(false).Plan(
            Written(Edited([.. methods.Select((method, index) => EditedMethodFixtures.Analysis(method.Method) with { Body = bodies[index] })]),
                [.. methods.Select(static method => method.Method)]),
            Lowering(bodies), UnitStore.Empty, new Types(), ledger).Holds(out var planned, out var obstacle), obstacle);
        return planned;
    }

    private static string? Obstacle(PatchLedger? ledger, bool filtered = false, bool appended = true)
    {
        var body = Body(New, [Catch(Overflow)]);
        Assert.False(Planner(filtered).Plan(Written(Edited(EditedMethodFixtures.Analysis(New) with { Body = body }), appended ? [New] : []),
            Lowering(body), UnitStore.Empty, new Types(), ledger).Holds(out _, out var obstacle));
        return obstacle;
    }

    private sealed class Descriptions(bool filtered) : IUnitExceptionGroupDescriber
    {
        public ImmutableArray<UnitExceptionGroup>? Describe(StructuredMethod method, ImmutableArray<CilExceptionRegion> regions) =>
            filtered ? null : [];
    }

    // A definition's ID is its row, and an identity's 77.
    private sealed class Types : ITypeLayoutProvider
    {
        public ProgramNumber StringTypeId => throw new NotSupportedException();

        public ProgramNumber TypeTypeId => throw new NotSupportedException();

        public ObjectLayout GetObjectLayout(CliTypeIdentity type) => new(77, 8, []);

        public bool GetObjectLayout(CliTypeIdentity type, out ObjectLayout layout) => throw new NotSupportedException();

        public ObjectLayout GetObjectLayout(EntityKey type) => new(type.MetadataToken & 0xFFFFFF, 8, []);
    }
}
