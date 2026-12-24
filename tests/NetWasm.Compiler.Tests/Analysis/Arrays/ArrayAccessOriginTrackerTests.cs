// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

using static ArrayAccessTestSupport;

// Where each value on the stack came from after an instruction, shown bottom first: a slot, a slot plus an offset, a
// constant (#), a row x[i], or ? for a value the tracker does not follow. Anything it does not know ends what the
// tracked stack can say: the stack is cleared.
public sealed class ArrayAccessOriginTrackerTests
{
    private static readonly CilOperand IntElement = new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.I4));
    private static readonly CilOperand ObjectElement =
        new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference));

    [Theory]
    // Slots, and a store forgetting the stored slot's values and rows already on the stack (other slots, rows of
    // other slots and constants stay).
    [InlineData("ldarg", "a1")]
    [InlineData("ldloc", "l0")]
    [InlineData("stloc", "? ? l1 a1[#2] #5 a1")]
    [InlineData("starg", "? ? l0")]
    // Constants, and a slot plus or minus one while the offset fits.
    [InlineData("ldc", "#3")]
    [InlineData("ldc of no constant", "?")]
    [InlineData("add", "a1+2")]
    [InlineData("subtract", "a1-2")]
    [InlineData("add past the end", "?")]
    [InlineData("subtract past the start", "?")]
    [InlineData("add constants", "?")]
    [InlineData("add slots", "?")]
    [InlineData("dup", "a1 a1")]
    [InlineData("nop", "a1")]
    [InlineData("readonly", "a1")]
    [InlineData("volatile", "a1")]
    [InlineData("unaligned", "a1")]
    // A reference read from an array slot at a known index is a row.
    [InlineData("ldelem.ref", "a0[a1]")]
    [InlineData("ldelem of a reference", "a0[#2]")]
    [InlineData("ldelem of an int", "?")]
    [InlineData("ldelem.ref at an offset array", "?")]
    [InlineData("ldelem.ref of a constant", "?")]
    [InlineData("ldelem.ref of a row", "?")]
    [InlineData("ldelem.ref at an unknown index", "?")]
    [InlineData("ldelema", "?")]
    [InlineData("negate", "a3 ?")]
    [InlineData("not", "a3 ?")]
    [InlineData("multiply", "a3 ?")]
    [InlineData("remainder", "a3 ?")]
    [InlineData("compare", "a3 ?")]
    [InlineData("stelem", "a3")]
    [InlineData("stelem.ref", "a3")]
    [InlineData("ldelem rank 2", "a3 ?")]
    [InlineData("ldelema rank 2", "a3 ?")]
    [InlineData("stelem rank 2", "a3")]
    [InlineData("ldelem rank 1", "")]
    [InlineData("stelem rank 1", "")]
    [InlineData("ldlen", "a3 ?")]
    [InlineData("ldfld", "a3 ?")]
    [InlineData("ldflda", "a3 ?")]
    [InlineData("ldobj", "a3 ?")]
    [InlineData("conv", "a3 ?")]
    [InlineData("conv.numeric", "a3 ?")]
    [InlineData("pop", "a3")]
    [InlineData("stsfld", "a3")]
    [InlineData("stfld", "a3")]
    [InlineData("stobj", "a3")]
    [InlineData("ldnull", "a3 ?")]
    [InlineData("ldstr", "a3 ?")]
    [InlineData("ldtoken", "a3 ?")]
    [InlineData("ldloca", "a3 ?")]
    [InlineData("ldarga", "a3 ?")]
    [InlineData("ldsfld", "a3 ?")]
    [InlineData("ldsflda", "a3 ?")]
    [InlineData("sizeof", "a3 ?")]
    [InlineData("call", "")]
    [InlineData("branch", "")]
    public void AnInstructionMovesTheOriginsOfTheStack(string shape, string after)
    {
        var (origins, instruction) = shape switch
        {
            "ldarg" => (Array.Empty<ArrayAccessOrigin>(), At(0, CilOperation.LoadArgument, new CilOperand.Index(1))),
            "ldloc" => ([], At(0, CilOperation.LoadLocal, new CilOperand.Index(0))),
            "stloc" => ([From(Local(0)), RowOf(Arg(0), From(Local(0))), From(Local(1)), RowOf(Arg(1), Constant(2)), Constant(5),
                From(Arg(1)), From(Arg(2))],
                At(0, CilOperation.StoreLocal, new CilOperand.Index(0))),
            "starg" => ([From(Arg(1), 1), RowOf(Arg(1), Constant(0)), From(Local(0)), From(Arg(2))],
                At(0, CilOperation.StoreArgument, new CilOperand.Index(1))),
            "ldc" => ([], At(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(3))),
            "ldc of no constant" => ([], At(0, CilOperation.LoadInt32)),
            "add" => ([From(Arg(1)), Constant(2)], At(0, CilOperation.Add)),
            "subtract" => ([From(Arg(1)), Constant(2)], At(0, CilOperation.Subtract)),
            "add past the end" => ([From(Arg(1), int.MaxValue), Constant(1)], At(0, CilOperation.Add)),
            "subtract past the start" => ([From(Arg(1), int.MinValue), Constant(1)], At(0, CilOperation.Subtract)),
            "add constants" => ([Constant(1), Constant(2)], At(0, CilOperation.Add)),
            "add slots" => ([From(Arg(1)), From(Arg(2))], At(0, CilOperation.Add)),
            "dup" => ([From(Arg(1))], At(0, CilOperation.Duplicate)),
            "nop" => ([From(Arg(1))], At(0, CilOperation.Nop)),
            "readonly" => ([From(Arg(1))], At(0, CilOperation.Readonly)),
            "volatile" => ([From(Arg(1))], At(0, CilOperation.Volatile)),
            "unaligned" => ([From(Arg(1))], At(0, CilOperation.Unaligned)),
            "ldelem.ref" => ([From(Arg(0)), From(Arg(1))], At(0, CilOperation.LoadArrayElementReference)),
            "ldelem of a reference" => ([From(Arg(0)), Constant(2)], At(0, CilOperation.LoadArrayElement, ObjectElement)),
            "ldelem of an int" => ([From(Arg(0)), From(Arg(1))], At(0, CilOperation.LoadArrayElement, IntElement)),
            "ldelem.ref at an offset array" => ([From(Arg(0), 1), From(Arg(1))], At(0, CilOperation.LoadArrayElementReference)),
            "ldelem.ref of a constant" => ([Constant(0), From(Arg(1))], At(0, CilOperation.LoadArrayElementReference)),
            "ldelem.ref of a row" => ([RowOf(Arg(0), From(Arg(1))), From(Arg(1))], At(0, CilOperation.LoadArrayElementReference)),
            "ldelem.ref at an unknown index" => ([From(Arg(0)), ArrayAccessOrigin.Unknown], At(0, CilOperation.LoadArrayElementReference)),
            "ldelema" => ([From(Arg(0)), From(Arg(1))], At(0, CilOperation.LoadArrayElementAddress, IntElement)),
            "negate" => ([From(Arg(3)), From(Arg(1))], At(0, CilOperation.Negate)),
            "not" => ([From(Arg(3)), From(Arg(1))], At(0, CilOperation.OnesComplement)),
            "multiply" => ([From(Arg(3)), From(Arg(1)), Constant(2)], At(0, CilOperation.Multiply)),
            "remainder" => ([From(Arg(3)), From(Arg(1)), Constant(2)], At(0, CilOperation.RemainderUnsigned)),
            "compare" => ([From(Arg(3)), From(Arg(1)), Constant(2)], At(0, CilOperation.CompareLessThanUnsigned)),
            "stelem" => ([From(Arg(3)), From(Arg(0)), From(Arg(1)), From(Arg(2))], At(0, CilOperation.StoreArrayElement, IntElement)),
            "stelem.ref" => ([From(Arg(3)), From(Arg(0)), From(Arg(1)), From(Arg(2))], At(0, CilOperation.StoreArrayElementReference)),
            "ldelem rank 2" => ([From(Arg(3)), From(Arg(0)), From(Arg(1)), From(Arg(2))], At(0, CilOperation.LoadRectangularArrayElement, Grid(2))),
            "ldelema rank 2" => ([From(Arg(3)), From(Arg(0)), From(Arg(1)), From(Arg(2))],
                At(0, CilOperation.LoadRectangularArrayElementAddress, Grid(2))),
            "stelem rank 2" => ([From(Arg(3)), From(Arg(0)), From(Arg(1)), From(Arg(2)), Constant(0)],
                At(0, CilOperation.StoreRectangularArrayElement, Grid(2))),
            "ldelem rank 1" => ([From(Arg(3)), From(Arg(0)), From(Arg(1))], At(0, CilOperation.LoadRectangularArrayElement, Grid(1))),
            "stelem rank 1" => ([From(Arg(3)), From(Arg(0)), From(Arg(1)), Constant(0)], At(0, CilOperation.StoreRectangularArrayElement, Grid(1))),
            "ldlen" => ([From(Arg(3)), From(Arg(0))], At(0, CilOperation.LoadArrayLength)),
            "ldfld" => ([From(Arg(3)), From(Arg(0))], At(0, CilOperation.LoadField)),
            "ldflda" => ([From(Arg(3)), From(Arg(0))], At(0, CilOperation.LoadFieldAddress)),
            "ldobj" => ([From(Arg(3)), From(Arg(0))], At(0, CilOperation.LoadObject)),
            "conv" => ([From(Arg(3)), From(Arg(0))], At(0, CilOperation.ConvertInt32)),
            "conv.numeric" => ([From(Arg(3)), From(Arg(0))], At(0, CilOperation.ConvertNumeric)),
            "pop" => ([From(Arg(3)), From(Arg(0))], At(0, CilOperation.Pop)),
            "stsfld" => ([From(Arg(3)), From(Arg(0))], At(0, CilOperation.StoreStaticField)),
            "stfld" => ([From(Arg(3)), From(Arg(0)), From(Arg(1))], At(0, CilOperation.StoreField)),
            "stobj" => ([From(Arg(3)), From(Arg(0)), From(Arg(1))], At(0, CilOperation.StoreObject)),
            "ldnull" => ([From(Arg(3))], At(0, CilOperation.LoadNull)),
            "ldstr" => ([From(Arg(3))], At(0, CilOperation.LoadString)),
            "ldtoken" => ([From(Arg(3))], At(0, CilOperation.LoadFieldToken)),
            "ldloca" => ([From(Arg(3))], At(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0))),
            "ldarga" => ([From(Arg(3))], At(0, CilOperation.LoadArgumentAddress, new CilOperand.Index(0))),
            "ldsfld" => ([From(Arg(3))], At(0, CilOperation.LoadStaticField)),
            "ldsflda" => ([From(Arg(3))], At(0, CilOperation.LoadStaticFieldAddress)),
            "sizeof" => ([From(Arg(3))], At(0, CilOperation.SizeOf)),
            "call" => ([From(Arg(3)), From(Arg(0))], At(0, CilOperation.Call)),
            _ => ([From(Arg(3)), From(Arg(0))], At(0, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0))),
        };
        var stack = origins.ToList();

        new ArrayAccessOriginTracker(new RectangularRankFinder(), NoVersionMarks.Instance).Track(instruction, stack);

        Assert.Equal(after, string.Join(" ", stack.Select(Name)));
    }

    // A loop version's mark returns its first argument, so that value keeps its origin and the others go: the index
    // over the array it is marked for, an address alone. A mark whose arguments the tracked stack does not hold ends
    // what it can say, as any other call does.
    [Theory]
    [InlineData(2, "a3 l0 a3", "a3 l0")]
    [InlineData(1, "a3 l0", "a3 l0")]
    [InlineData(2, "l0", "")]
    [InlineData(0, "a3 l0 a3", "")]
    public void AMarkKeepsItsFirstArgumentsOrigin(int arguments, string before, string after)
    {
        var stack = before.Split(' ').Select(static name => From(name[0] == 'a' ? Arg(name[1] - '0') : Local(name[1] - '0'))).ToList();

        new ArrayAccessOriginTracker(new RectangularRankFinder(), new Marks(arguments)).Track(At(0, CilOperation.Call), stack);

        Assert.Equal(after, string.Join(" ", stack.Select(Name)));
    }

    [Fact]
    public void MissingInputFails()
    {
        var tracker = new ArrayAccessOriginTracker(new RectangularRankFinder(), NoVersionMarks.Instance);

        Assert.Throws<ArgumentNullException>(() => new ArrayAccessOriginTracker(null!, NoVersionMarks.Instance));
        Assert.Throws<ArgumentNullException>(() => new ArrayAccessOriginTracker(new RectangularRankFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => tracker.Track(null!, []));
        Assert.Throws<ArgumentNullException>(() => tracker.Track(At(0, CilOperation.Nop), null!));
    }

    // Every call is a mark taking the given number of arguments.
    private sealed class Marks(int arguments) : IVersionMarkReader
    {
        public int Read(CilInstruction instruction) => arguments;
    }

    private static CilOperand.TypeIdentity Grid(int rank) =>
        new CilOperand.TypeIdentity(CliTypeIdentity.Array(CliTypeIdentity.FromStackKind(CliValueKind.I4), rank));
}
