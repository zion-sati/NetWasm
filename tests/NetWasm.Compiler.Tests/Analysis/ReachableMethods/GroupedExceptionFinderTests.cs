// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReachableMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ReachableMethods.ReachableFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ReachableMethods;

// What each instruction with entry stacks can throw and which handlers can run, by the group of the comparison with typeof that
// guards them.
public sealed class GroupedExceptionFinderTests
{
    private static readonly ReachabilityExceptionRequirement NullReference = new(ManagedExceptionKind.NullReference, null);
    private static readonly ReachabilityExceptionRequirement Overflow = new(ManagedExceptionKind.Overflow, null);
    private static readonly ReachabilityExceptionRequirement DivideByZero = new(ManagedExceptionKind.DivideByZero, null);

    private readonly ArrayStores _arrayStores = new();
    private readonly Discovery _discovery = new();

    // A try over a leave and a catch handler at offset 1, both leaving for the return.
    private static readonly CilMethodBody WithHandler = Body(
        [At(0, CilOperation.Leave, new CilOperand.BranchTarget(2)), At(1, CilOperation.Leave, new CilOperand.BranchTarget(2)), At(2, CilOperation.Return)],
        [new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, new EntityKey(Assembly, 90), null)]);

    [Fact]
    public void WithoutGroupsEveryInstructionWithStacksIsAskedInTheOnePart()
    {
        _discovery.Results[0] = [NullReference];
        _discovery.Results[2] = [Overflow, DivideByZero];
        var body = Managed(Straight(3), 0, 2);

        var grouped = Create().Find(body, null, 0);

        Assert.Equal([[NullReference, Overflow, DivideByZero]], grouped.Requirements.Select(part => part.ToArray()));
        Assert.Equal([0, 2], _discovery.Offsets);
        Assert.Same(body.Body, _arrayStores.Received);
        Assert.Same(body.ControlFlow.InstructionEntryStacks, _arrayStores.EntryStacks);
        Assert.All(_discovery.Bodies, discovered => Assert.Same(_arrayStores.Proved, discovered));
    }

    [Fact]
    public void ComparisonsPartsGetTheExceptionsOfTheirOwnInstructions()
    {
        _discovery.Results[0] = [NullReference];
        _discovery.Results[1] = [Overflow];
        _discovery.Results[2] = [DivideByZero];
        var partition = new TypeSwitchPartition([], [0, 1, 2]);

        var grouped = Create().Find(Managed(Straight(3)), partition, 2);

        Assert.Equal([[NullReference], [Overflow], [DivideByZero]], grouped.Requirements.Select(part => part.ToArray()));
        Assert.Equal(3, grouped.Regions.Length);
    }

    [Fact]
    public void AHandlerWhoseTryHoldsReachableCodeCanRun()
    {
        var grouped = Create().Find(Managed(WithHandler), null, 0);

        Assert.Equal(WithHandler.ExceptionRegions, grouped.Regions[0]);
    }

    [Fact]
    public void AHandlerAComparisonGuardsBelongsToItsGroup()
    {
        var partition = new TypeSwitchPartition([], [0, 1, 0]);

        var grouped = Create().Find(Managed(WithHandler), partition, 1);

        Assert.Empty(grouped.Regions[0]);
        Assert.Equal(WithHandler.ExceptionRegions, grouped.Regions[1]);
    }

    [Fact]
    public void AHandlerWhoseTryNothingReachesCannotRun()
    {
        var body = Body(
            [At(0, CilOperation.Return), At(1, CilOperation.Leave, new CilOperand.BranchTarget(3)), At(2, CilOperation.Leave, new CilOperand.BranchTarget(3)),
                At(3, CilOperation.Return)],
            [new(CilExceptionRegionKind.Catch, 1, 1, 2, 1, new EntityKey(Assembly, 90), null)]);

        Assert.Empty(Create().Find(Managed(body), null, 0).Regions[0]);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => new GroupedExceptionFinder(null!, _discovery));
        Assert.Throws<ArgumentNullException>(() => new GroupedExceptionFinder(_arrayStores, null!));
        Assert.Throws<ArgumentNullException>(() => Create().Find(null!, null, 0));
    }

    private GroupedExceptionFinder Create() => new(_arrayStores, _discovery);

    // Answers with a body of its own.
    private sealed class ArrayStores : IArrayStoreProver
    {
        public CilMethodBody? Received { get; private set; }

        public IReadOnlyDictionary<int, ImmutableArray<CliValueKind>>? EntryStacks { get; private set; }

        public CilMethodBody? Proved { get; private set; }

        public CilMethodBody Prove(CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks)
        {
            (Received, EntryStacks) = (body, instructionEntryStacks);
            return Proved = body with { ArrayStoreProof = new(body.Instructions, [0]) };
        }
    }

    private sealed class Discovery : IImplicitExceptionDiscovery
    {
        public Dictionary<int, ImmutableArray<ReachabilityExceptionRequirement>> Results { get; } = [];

        public List<int> Offsets { get; } = [];

        public List<CilMethodBody> Bodies { get; } = [];

        public ImmutableArray<ReachabilityExceptionRequirement> Discover(CilMethodBody body, CilInstruction instruction)
        {
            Offsets.Add(instruction.Offset);
            Bodies.Add(body);
            return Results.GetValueOrDefault(instruction.Offset, []);
        }
    }
}
