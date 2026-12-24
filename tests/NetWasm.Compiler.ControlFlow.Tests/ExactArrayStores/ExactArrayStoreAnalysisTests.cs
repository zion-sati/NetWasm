// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores.ExactArrayFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores;

// A store is exact when the slot under its index and value holds an array of exact elements. The solution is scripted.
public sealed class ExactArrayStoreAnalysisTests
{
    private readonly States _states = new();
    private readonly ImmutableArray<CliTypeIdentity> _locals = [Of(StringType)];

    public static TheoryData<CilOperation, bool[]?, bool> Stores => new()
    {
        { CilOperation.StoreArrayElementReference, [true, false, false], true },
        { CilOperation.StoreArrayElement, [true, false, false], true },
        { CilOperation.StoreArrayElementReference, [false, true, false, false], true },
        { CilOperation.StoreArrayElementReference, [false, true, true], false },
        { CilOperation.StoreArrayElementReference, [true, true], false },
        { CilOperation.StoreArrayElementReference, null, false },
        { CilOperation.Nop, [true, true, true], false },
    };

    [Theory]
    [MemberData(nameof(Stores))]
    public void FindsTheStoresWhoseArraySlotIsExact(CilOperation operation, bool[]? state, bool exact)
    {
        var instructions = ImmutableArray.Create(At(0, CilOperation.Nop), At(1, operation), At(2, CilOperation.Return));
        _states.Result = [null, state, null];

        var stores = Analysis().ExactStores(instructions, Stacks((0, 0)), _locals, Arguments);

        Assert.Equal(exact ? [1] : [], stores.Order());
    }

    [Fact]
    public void ReportsEachExactStoreByItsOffset()
    {
        var instructions = ImmutableArray.Create(At(10, CilOperation.StoreArrayElementReference),
            At(20, CilOperation.StoreArrayElementReference), At(30, CilOperation.StoreArrayElement));
        _states.Result = [[true, false, false], [false, false, false], [true, false, false]];

        Assert.Equal([10, 30], Analysis().ExactStores(instructions, Stacks((10, 0)), _locals, Arguments).Order());
    }

    [Fact]
    public void PassesWhatItWasGivenToTheSolver()
    {
        var instructions = ImmutableArray.Create(At(0, CilOperation.StoreArrayElementReference));
        var stacks = Stacks((0, 0));
        _states.Result = [null];

        Analysis().ExactStores(instructions, stacks, _locals, Arguments);

        Assert.Equal(instructions, _states.Instructions);
        Assert.Same(stacks, _states.Stacks);
        Assert.Equal(_locals, _states.Locals);
        Assert.Same(Arguments, _states.Arguments);
    }

    [Fact]
    public void ABodyWithNoStoreIsNotSolved()
    {
        var instructions = ImmutableArray.Create(At(0, CilOperation.Nop), At(1, CilOperation.Return));

        Assert.Empty(Analysis().ExactStores(instructions, Stacks((0, 0)), _locals, Arguments));
        Assert.Equal(0, _states.Calls);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var analysis = Analysis();

        Assert.Throws<ArgumentNullException>(() => new ExactArrayStoreAnalysis(null!));
        Assert.Throws<ArgumentNullException>(() => analysis.ExactStores([], null!, _locals, Arguments));
        Assert.Throws<ArgumentNullException>(() => analysis.ExactStores([], Stacks((0, 0)), _locals, null!));
    }

    private static readonly Func<int, CliTypeIdentity> Arguments = static _ => Of(ObjectType);

    private ExactArrayStoreAnalysis Analysis() => new(_states);

    private sealed class States : IExactArrayStateSolver
    {
        public bool[]?[] Result { get; set; } = [];

        public int Calls { get; private set; }

        public ImmutableArray<CilInstruction> Instructions { get; private set; }

        public IReadOnlyDictionary<int, ImmutableArray<CliValueKind>>? Stacks { get; private set; }

        public ImmutableArray<CliTypeIdentity> Locals { get; private set; }

        public Func<int, CliTypeIdentity>? Arguments { get; private set; }

        public bool[]?[] Solve(
            ImmutableArray<CilInstruction> instructions,
            IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
            ImmutableArray<CliTypeIdentity> localSignatureTypes,
            Func<int, CliTypeIdentity> argumentType)
        {
            Calls++;
            Instructions = instructions;
            Stacks = instructionEntryStacks;
            Locals = localSignatureTypes;
            Arguments = argumentType;
            return Result;
        }
    }
}
