// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class UnwrittenStackValueFinderTests
{
    private const CliValueKind Struct = CliValueKind.ValueType;
    private const CliValueKind Number = CliValueKind.I4;
    private const CliValueKind Pointer = CliValueKind.ManagedAddress;

    private static readonly UnwrittenStackValueFinder Finder = new();

    // ldloc T; ldloca U; ldc; stfld; ldloc U; call(T, U).
    [Fact]
    public void AValueIsUnwrittenFromItsPushToTheInstructionBeforeTheCallThatTakesIt()
    {
        var method = Entered(
            Method([Pair, Pair], Block(0, Return(9), Load(0), Address(1, 1), Value(2), StoreField(3, "A"), Load(4, 1),
                Call(5, new(IntType, [Pair, Pair])))),
            (0, []), (1, [Struct]), (2, [Struct, Pointer]), (3, [Struct, Pointer, Number]), (4, [Struct]), (5, [Struct, Struct]));

        Assert.Equal(Positions((1, 0), (2, 0), (3, 0), (4, 0)), Finder.Find(method, [0]));
        Assert.Equal(Positions((1, 0), (2, 0), (3, 0), (4, 0), (2, 1), (3, 1)), Finder.Find(method, [0, 1, 4]));
    }

    // A store takes a call's result, and it may throw with the result on the stack.
    [Fact]
    public void AStoreThatTakesTheValueFindsItUnwritten()
    {
        var method = Entered(
            Method([Pair], Block(0, Return(9), Address(0), MakePair(1), At(2, CilOperation.StoreObject), Value(3))),
            (0, []), (1, [Pointer]), (2, [Pointer, Struct]), (3, []));

        Assert.Equal(Positions((2, 1)), Finder.Find(method, [1]));
    }

    // ldarga A; dup; ldfld; stloc; ldfld: the copy of the address was never written either.
    [Fact]
    public void ACopyOfTheValueIsUnwrittenToo()
    {
        var method = Entered(
            Method([Pair], Block(0, Return(9), Value(0), Address(1), At(2, CilOperation.Duplicate), LoadField(3, "A"),
                At(4, CilOperation.StoreLocal, new CilOperand.Index(1)), LoadField(5, "B"), Value(6))),
            (0, []), (1, [Number]), (2, [Number, Pointer]), (3, [Number, Pointer, Pointer]), (4, [Number, Pointer, Number]),
            (5, [Number, Pointer]), (6, [Number, Number]));

        Assert.Equal(Positions((2, 1), (3, 1), (3, 2), (4, 1), (5, 1)), Finder.Find(method, [1]));
        Assert.Equal(Positions((1, 0), (2, 0), (3, 0), (4, 0), (5, 0), (6, 0)), Finder.Find(method, [0]));
    }

    [Fact]
    public void AnotherBlockStartsWithNone()
    {
        var method = Entered(
            Method([Pair], Block(0, Return(9), Load(0)), Block(1, Return(9), Value(1), Value(2))),
            (0, []), (1, [Struct]), (2, [Struct, Number]));

        Assert.Empty(Finder.Find(method, [0]));
    }

    [Fact]
    public void AValueTheBlockEndsWithOrNoPathReachesIsNoneToFind()
    {
        var last = Entered(Method([Pair], Block(0, Return(9), Load(0))), (0, []));
        var unreached = Method([Pair], Block(0, Return(9), Load(0), At(1, CilOperation.Pop)));
        var kept = Entered(Method([Pair], Block(0, Return(9), Load(0), Value(1))), (0, []), (1, [Struct]));

        Assert.Empty(Finder.Find(last, [0]));
        Assert.Empty(Finder.Find(unreached, [0]));
        Assert.Equal(Positions((1, 0)), Finder.Find(kept, [0]));
        Assert.Empty(Finder.Find(kept, []));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => Finder.Find(null!, []));
        Assert.Throws<ArgumentNullException>(() => Finder.Find(Method([Pair], Block(0, Return(9))), null!));
    }

    private static ImmutableHashSet<(int, int)> Positions(params (int, int)[] positions) => [.. positions];
}
