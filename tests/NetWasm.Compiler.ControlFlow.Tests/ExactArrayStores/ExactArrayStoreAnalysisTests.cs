// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores.ExactArrayFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores;

// A store is exact when the slot under its index and value holds an array of exact elements that the value is one of. The
// solution is scripted.
public sealed class ExactArrayStoreAnalysisTests
{
    private readonly States _states = new();
    private readonly ImmutableArray<CliTypeIdentity> _locals = [Of(StringType)];

    private static readonly StackSlot Strings = new(Of(StringType), IsExactArray: true);
    private static readonly StackSlot Objects = new(Of(ObjectType), IsExactArray: true);
    private static readonly StackSlot Text = new(StringType);

    public static TheoryData<CilOperation, StackSlot[]?, bool> Stores => new()
    {
        { CilOperation.StoreArrayElementReference, [Strings, default, Text], true },
        { CilOperation.StoreArrayElement, [Strings, default, Text], true },
        { CilOperation.StoreArrayElementReference, [default, Strings, default, Text], true },
        { CilOperation.StoreArrayElementReference, [Strings, default, StackSlot.Null], true },
        // An object[] made as one takes anything.
        { CilOperation.StoreArrayElementReference, [Objects, default, default], true },
        { CilOperation.StoreArrayElementReference, [Objects, default, Text], true },
        // A value the array's elements may not be: a rewrite put the string[] where the source had an object[].
        { CilOperation.StoreArrayElementReference, [Strings, default, new(ObjectType)], false },
        { CilOperation.StoreArrayElementReference, [Strings, default, default], false },
        { CilOperation.StoreArrayElement, [Strings, default, new(ObjectType)], false },
        // An array that may be of a narrower type.
        { CilOperation.StoreArrayElementReference, [new(Of(StringType)), default, Text], false },
        { CilOperation.StoreArrayElementReference, [new(Of(ObjectType)), default, StackSlot.Null], false },
        { CilOperation.StoreArrayElementReference, [default, Strings, Text], false },
        { CilOperation.StoreArrayElementReference, [Strings, Text], false },
        { CilOperation.StoreArrayElementReference, null, false },
        { CilOperation.Nop, [Strings, default, Text], false },
    };

    [Theory]
    [MemberData(nameof(Stores))]
    public void FindsTheStoresWhoseArrayIsExactAndTakesTheValue(CilOperation operation, StackSlot[]? state, bool exact)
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
        _states.Result = [[Strings, default, Text], [default, default, Text], [Objects, default, Text]];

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
        public StackSlot[]?[] Result { get; set; } = [];

        public int Calls { get; private set; }

        public ImmutableArray<CilInstruction> Instructions { get; private set; }

        public IReadOnlyDictionary<int, ImmutableArray<CliValueKind>>? Stacks { get; private set; }

        public ImmutableArray<CliTypeIdentity> Locals { get; private set; }

        public Func<int, CliTypeIdentity>? Arguments { get; private set; }

        public StackSlot[]?[] Solve(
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
