// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class LoopArrayReadFinderTests
{
    private static readonly ArrayReferenceSlot Array = new(false, 0);
    private static readonly CilOperand None = new CilOperand.None();

    [Theory]
    [InlineData(CilOperation.LoadArrayElement)]
    [InlineData(CilOperation.LoadArrayElementReference)]
    [InlineData(CilOperation.LoadArrayElementAddress)]
    public void AnElementAtAnIndexTheLoopKeepsIsFound(CilOperation read)
    {
        Assert.Equal([Array], Find((CilOperation.LoadLocal, new CilOperand.Index(3)), (read, None)));
        Assert.Equal([Array], Find((CilOperation.LoadArgument, new CilOperand.Index(3)), (read, None)));
        Assert.Equal([Array], Find((CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), (read, None)));
    }

    [Fact]
    public void AnElementAtAnIndexTheLoopChangesIsNotFound()
    {
        Assert.Empty(Find((CilOperation.LoadLocal, new CilOperand.Index(3)), (CilOperation.LoadArrayElement, None), (CilOperation.StoreLocal, new CilOperand.Index(3))));
        Assert.Empty(Find((CilOperation.LoadArgument, new CilOperand.Index(3)), (CilOperation.LoadArrayElement, None), (CilOperation.StoreArgument, new CilOperand.Index(3))));
        // The local and the argument of one number are two variables.
        Assert.Equal([Array], Find((CilOperation.LoadLocal, new CilOperand.Index(3)), (CilOperation.LoadArrayElement, None), (CilOperation.StoreArgument, new CilOperand.Index(3))));
        // What computes the index isn't followed.
        Assert.Empty(Find((CilOperation.Add, None), (CilOperation.LoadArrayElement, None)));
        Assert.Empty(new LoopArrayReadFinder().Find([new(1, 2, CilOperation.LoadArrayElement, None)], Accesses, Grids()));
    }

    [Fact]
    public void AnotherAccessIsNotFoundUnlessTheArrayHasSeveralDimensions()
    {
        CilInstruction[] loop = [new(0, 1, CilOperation.LoadLocal, new CilOperand.Index(3)), new(1, 2, CilOperation.LoadArrayLength, None)];

        Assert.Empty(new LoopArrayReadFinder().Find(loop, Accesses, Grids()));
        Assert.Equal([Array], new LoopArrayReadFinder().Find(loop, Accesses, Grids(Array)));
        Assert.Empty(new LoopArrayReadFinder().Find(loop, new Dictionary<int, ArrayReferenceSlot>(), Grids(Array)));
    }

    [Fact]
    public void RejectsMissingInput()
    {
        var finder = new LoopArrayReadFinder();

        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, Accesses, Grids()));
        Assert.Throws<ArgumentNullException>(() => finder.Find([], null!, Grids()));
        Assert.Throws<ArgumentNullException>(() => finder.Find([], Accesses, null!));
    }

    // The instruction at offset 1 is the access.
    private static Dictionary<int, ArrayReferenceSlot> Accesses => new() { [1] = Array };

    private static HashSet<ArrayReferenceSlot> Grids(params ArrayReferenceSlot[] slots) => [.. slots];

    private static IReadOnlySet<ArrayReferenceSlot> Find(params (CilOperation Operation, CilOperand Operand)[] loop) =>
        new LoopArrayReadFinder().Find([.. loop.Select(static (step, index) => new CilInstruction(index, index + 1, step.Operation, step.Operand))], Accesses, Grids());
}
