// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.ReceiverDereferences;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ReceiverDereferences;

// The constructor of a struct with a reference in argument 1: what it may do before it reads a field of the reference.
public sealed class ConstructorDereferenceDeciderTests
{
    private static readonly CilOperand Field = new CilOperand.Entity(new(Assembly, 0x04000001));
    private static readonly HashSet<int> First = [1];

    [Theory]
    [InlineData("reads the argument", true)]
    [InlineData("stores the argument and constants first", true)]
    [InlineData("clears a field first", true)]
    [InlineData("reads another argument", false)]
    [InlineData("reads its own field", false)]
    [InlineData("reads a constant's field", false)]
    [InlineData("stores to the argument's field", false)]
    [InlineData("takes the address of the argument's field", false)]
    [InlineData("clears what an argument points to", false)]
    [InlineData("calls first", false)]
    [InlineData("branches first", false)]
    [InlineData("returns", false)]
    [InlineData("ends", false)]
    public void TellsWhetherANullArgumentThrowsFirst(string shape, bool first)
    {
        (CilOperation, CilOperand?)[] read = [Argument(1), (CilOperation.LoadField, Field)];
        (CilOperation, CilOperand?)[] code = shape switch
        {
            "reads the argument" => [Argument(0), .. read, (CilOperation.StoreField, Field)],
            // this._list = list; this._index = 0; this._next = null; this._version = list._version, with a nop between.
            "stores the argument and constants first" =>
            [
                Argument(0), Argument(1), (CilOperation.StoreField, Field), (CilOperation.Nop, null),
                Argument(0), (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), (CilOperation.StoreField, Field),
                Argument(0), (CilOperation.LoadNull, null), (CilOperation.Nop, null), (CilOperation.StoreField, Field),
                Argument(0), .. read,
            ],
            "clears a field first" =>
                [Argument(0), (CilOperation.LoadFieldAddress, Field), (CilOperation.InitializeObject, null), Argument(0), .. read],
            "reads another argument" => [Argument(0), Argument(2), (CilOperation.LoadField, Field)],
            "reads its own field" => [Argument(0), Argument(0), (CilOperation.LoadField, Field)],
            "reads a constant's field" => [Argument(0), (CilOperation.LoadNull, null), (CilOperation.LoadField, Field)],
            "stores to the argument's field" => [Argument(1), Argument(2), (CilOperation.StoreField, Field), .. read],
            "takes the address of the argument's field" => [Argument(0), Argument(1), (CilOperation.LoadFieldAddress, Field), .. read],
            "clears what an argument points to" => [Argument(2), (CilOperation.InitializeObject, null), .. read],
            "calls first" => [(CilOperation.Call, null), .. read],
            "branches first" => [(CilOperation.Branch, Target(1)), .. read],
            "returns" => [(CilOperation.Return, null)],
            _ => [Argument(0)],
        };

        Assert.Equal(first, new ConstructorDereferenceDecider().DereferencesFirst(Body(code), First));
    }

    // The read is the second instruction, at offset 1: a handler of a try that holds it would see what it throws.
    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(0, 2, false)]
    [InlineData(0, 1, true)]
    [InlineData(2, 1, true)]
    public void AReadInsideATryDoesNotThrowToTheCaller(int tryOffset, int tryLength, bool first)
    {
        var body = Body([Argument(1), (CilOperation.LoadField, Field), (CilOperation.Pop, null)]) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, tryOffset, tryLength, 3, 1, null, null)],
        };

        Assert.Equal(first, new ConstructorDereferenceDecider().DereferencesFirst(body, First));
    }

    [Fact]
    public void RejectsNulls()
    {
        var decider = new ConstructorDereferenceDecider();
        Assert.Throws<ArgumentNullException>(() => decider.DereferencesFirst(null!, First));
        Assert.Throws<ArgumentNullException>(() => decider.DereferencesFirst(Body([]), null!));
    }

    private static (CilOperation, CilOperand?) Argument(int index) => (CilOperation.LoadArgument, new CilOperand.Index(index));

    private static CilMethodBody Body((CilOperation Operation, CilOperand? Operand)[] code) =>
        InliningShapes.Body([], [.. code.Select(static (item, offset) => I(offset, item.Operation, item.Operand))]);
}
