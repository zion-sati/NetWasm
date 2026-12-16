// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(array), index) where the index is below the array's length.
public sealed partial class ByRefNullCheckPlannerTests
{
    private static CliTypeIdentity Byte => CliTypeIdentity.Primitive("u1", Integer);
    // Unsafe.Add<int>(ref int, int), Unsafe.Add<byte>(ref byte, int) and MemoryMarshal.GetArrayDataReference<int>(int[]).
    private static MethodInstanceModel AddInt32 => Generic(0x06000002, "Add", Int32, Address, Address, Integer);
    private static MethodInstanceModel AddByte => Generic(0x06000002, "Add", Byte, Address, Address, Integer);
    private static MethodInstanceModel DataReferenceInt32 => Generic(0x06000003, "GetArrayDataReference", Int32, Address, Reference);

    // How a body that writes an element after a branch on (uint)index < (uint)array.Length (ElementWrite) differs from
    // the one the planner proves.
    public enum ElementShape
    {
        // The array in argument 0, the index in argument 1, read where the address is made.
        Bounded,
        // Argument 0 is an array no caller passes null, which a load reads as a non-null value.
        NonNullArgumentArray,
        // Unsafe.Add<byte> of an int's data reference: a step of another element type.
        OtherElementType,
        // The index is argument 2, which the branch does not bound.
        OtherIndex,
        // The data reference is of argument 2's array.
        OtherArray,
        // The index is read, then its slot stored, before Unsafe.Add.
        IndexStoredBetween,
        // The data reference is retyped by Unsafe.As before Unsafe.Add.
        DataReferenceRetyped,
        // The data reference is stored to a ref local and read back.
        DataReferenceThroughLocal,
        // Unsafe.Add of a local's address, in a body without a data reference.
        LocalAddress,
    }

    // The element's address is non-null only where the branch bounds the same index by the same array's length, and the
    // address steps from the array's own data reference by its element type.
    [Theory]
    [InlineData(ElementShape.Bounded, true)]
    [InlineData(ElementShape.NonNullArgumentArray, true)]
    [InlineData(ElementShape.OtherElementType, false)]
    [InlineData(ElementShape.OtherIndex, false)]
    [InlineData(ElementShape.OtherArray, false)]
    [InlineData(ElementShape.IndexStoredBetween, false)]
    [InlineData(ElementShape.DataReferenceRetyped, false)]
    [InlineData(ElementShape.DataReferenceThroughLocal, false)]
    [InlineData(ElementShape.LocalAddress, false)]
    public void AnArrayElementAddressIsProvenWhereItsIndexIsBounded(ElementShape shape, bool proven)
    {
        var (code, stacks, write) = ElementWrite(shape);

        var plan = Plan(Flow(code, stacks, nonNullArguments: shape == ElementShape.NonNullArgumentArray ? [0] : null));

        Assert.Equal(proven, plan.Contains(write));
    }

    private static ((CilOperation, CilOperand)[] Code, ImmutableArray<CliValueKind>[] Stacks, int Write) ElementWrite(ElementShape shape)
    {
        List<(CilOperation, CilOperand, ImmutableArray<CliValueKind>)> body =
        [
            // 0 ldarg.1; 1 ldarg.0; 2 ldlen; 3 conv.i4; 4 bge.un past the write
            (CilOperation.LoadArgument, Index(1), []), (CilOperation.LoadArgument, Index(0), [Integer]),
            (CilOperation.LoadArrayLength, None, [Integer, Reference]), (CilOperation.ConvertInt32, None, [Integer, Native]),
            (CilOperation.BranchIfGreaterThanOrEqualUnsigned, None, [Integer, Integer]),
        ];
        if (shape == ElementShape.LocalAddress)
        {
            body.Add((CilOperation.LoadLocalAddress, Index(0), []));
        }
        else
        {
            body.Add((CilOperation.LoadArgument, Index(shape == ElementShape.OtherArray ? 2 : 0), []));
            body.Add((CilOperation.Call, new CilOperand.MethodInstance(DataReferenceInt32), [Reference]));
        }
        if (shape == ElementShape.DataReferenceRetyped) body.Add((CilOperation.Call, new CilOperand.MethodInstance(Retype), [Address]));
        if (shape == ElementShape.DataReferenceThroughLocal)
        {
            body.Add((CilOperation.StoreLocal, Index(0), [Address]));
            body.Add((CilOperation.LoadLocal, Index(0), []));
        }
        body.Add((CilOperation.LoadArgument, Index(shape == ElementShape.OtherIndex ? 2 : 1), [Address]));
        if (shape == ElementShape.IndexStoredBetween)
        {
            body.Add((CilOperation.LoadArgument, Index(2), [Address, Integer]));
            body.Add((CilOperation.StoreArgument, Index(1), [Address, Integer, Integer]));
        }
        body.Add((CilOperation.Call, new CilOperand.MethodInstance(shape == ElementShape.OtherElementType ? AddByte : AddInt32),
            [Address, Integer]));
        body.Add((CilOperation.LoadInt32, new CilOperand.ConstantI4(1), [Address]));
        body.Add((CilOperation.StoreObject, Value, [Address, Integer]));
        var write = body.Count - 1;
        body.Add((CilOperation.Return, None, []));
        body.Add((CilOperation.Return, None, []));
        body[4] = (CilOperation.BranchIfGreaterThanOrEqualUnsigned, new CilOperand.BranchTarget(body.Count - 1), [Integer, Integer]);
        return ([.. body.Select(static entry => (entry.Item1, entry.Item2))], [.. body.Select(static entry => entry.Item3)], write);
    }
}
