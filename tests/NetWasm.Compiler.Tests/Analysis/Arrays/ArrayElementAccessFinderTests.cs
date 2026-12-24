// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// The proven element accesses of a loop at its counter plus a constant, of arrays the loop does not write.
public sealed class ArrayElementAccessFinderTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    private static readonly MethodInstanceModel Mark = Method(1);
    private static readonly MethodInstanceModel Unknown = Method(2);
    private static readonly ArrayElementAccessFinder Finder = new(new ValueStartFinder(new Stack()), new SequenceCounterIndexReader(),
        new Intrinsics());

    private static (CilOperation, CilOperand) Element(CilOperation operation, CliTypeIdentity element) =>
        (operation, new CilOperand.TypeIdentity(element));

    private static (CilOperation, CilOperand) Call(MethodInstanceModel method) => (CilOperation.Call, new CilOperand.MethodInstance(method));

    // A loop from 1 to its backward branch, counter local 0, array local 1; the body is the shape's code, then the
    // counter's update. Instruction 0 is before the loop.
    private static (CilMethodBody Body, int Back) Loop((CilOperation, CilOperand)[] code, (CilOperation, CilOperand)? before = null)
    {
        var body = Body([], [before ?? Op(CilOperation.Nop), Op(CilOperation.Nop), .. code, Local(CilOperation.LoadLocal, 0), Int(1),
            Op(CilOperation.Add), Local(CilOperation.StoreLocal, 0), Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 1),
            Op(CilOperation.Return)]);
        return (body, body.Instructions.Length - 2);
    }

    private static ImmutableArray<ArrayElementAccess> Find(
        CilMethodBody body, int back, ImmutableHashSet<(bool, int)>? addressed = null, params int[] unproven)
    {
        var accesses = body.Instructions
            .Where(instruction => instruction.Operation is CilOperation.LoadArrayElement or CilOperation.StoreArrayElement
                or CilOperation.LoadArrayElementAddress && !unproven.Contains(instruction.Offset))
            .Select(instruction => instruction.Offset);
        var proof = new ArrayBoundsProof(body.Instructions, body.Locals, body.LocalSignatureTypes, [.. accesses]);
        return Finder.Find(body, proof, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(body), 1, back, 0, addressed ?? []);
    }

    [Fact]
    public void FindsLoadsStoresAndAddressesAtTheCounterPlusAConstant()
    {
        var (body, back) = Loop(
        [
            Local(CilOperation.LoadLocal, 1), Local(CilOperation.LoadLocal, 0), Element(CilOperation.LoadArrayElement, Int32), Op(CilOperation.Pop),
            Local(CilOperation.LoadArgument, 2), Local(CilOperation.LoadLocal, 0), Int(2), Op(CilOperation.Add),
            Element(CilOperation.LoadArrayElement, Int64), Op(CilOperation.Pop),
            Local(CilOperation.LoadLocal, 1), Local(CilOperation.LoadLocal, 0), Op(CilOperation.Nop), Int(1), Op(CilOperation.Subtract),
            Local(CilOperation.LoadLocal, 3), Op(CilOperation.Nop), Int(1), Op(CilOperation.Add), Element(CilOperation.StoreArrayElement, Int32),
            Local(CilOperation.LoadLocal, 1), Local(CilOperation.LoadLocal, 0), Element(CilOperation.LoadArrayElementAddress, Int32),
            Op(CilOperation.Pop),
        ]);

        Assert.Equal(
        [
            new ArrayElementAccess(2, 3, 3, 4, 0, ArrayElementAccessKind.Load, Int32, (false, 1)),
            new ArrayElementAccess(6, 7, 9, 10, 2, ArrayElementAccessKind.Load, Int64, (true, 2)),
            new ArrayElementAccess(12, 13, 16, 21, -1, ArrayElementAccessKind.Store, Int32, (false, 1)),
            new ArrayElementAccess(22, 23, 23, 24, 0, ArrayElementAccessKind.Address, Int32, (false, 1)),
        ], Find(body, back));
    }

    [Fact]
    public void AMarkedIndexGoesWithTheIndex()
    {
        var (body, back) = Loop(
        [
            Local(CilOperation.LoadLocal, 1), Local(CilOperation.LoadLocal, 0), Local(CilOperation.LoadLocal, 1), Call(Mark),
            Element(CilOperation.LoadArrayElement, Int32), Op(CilOperation.Pop),
        ]);

        var (array, start, end, operation, offset, kind, element, variable) = Assert.Single(Find(body, back));

        Assert.Equal((2, 3, 5, 6, 0, ArrayElementAccessKind.Load, Int32, (false, 1)), (array, start, end, operation, offset, kind, element, variable));
    }

    public static TheoryData<string> Rejected() =>
    [
        "an unproven access", "a byte element", "an element of another size", "a store of an unknown value", "a store of two values",
        "a store of a duplicated value", "a store whose value starts before the loop", "another counter", "a counter times a constant",
        "a constant from a local", "a constant of int.MinValue", "a sum of another local", "a sum started before the loop",
        "an array loaded before the loop", "an argument the loop writes", "an access with nothing before it in the loop", "an array from a constant", "an array the loop writes", "an array whose address is taken",
        "a branch inside the access", "a branch into the access", "an unknown call", "no operand",
    ];

    [Theory]
    [MemberData(nameof(Rejected))]
    public void ShapeHasNoAccess(string shape)
    {
        var array = Local(CilOperation.LoadLocal, 1);
        var index = Local(CilOperation.LoadLocal, 0);
        var load = Element(CilOperation.LoadArrayElement, Int32);
        (CilOperation, CilOperand)[] code = shape switch
        {
            "a byte element" => [array, index, Element(CilOperation.LoadArrayElement, Byte), Op(CilOperation.Pop)],
            "an element of another size" => [array, index, Element(CilOperation.LoadArrayElement,
                CliTypeIdentity.Named(ValidationTestData.Assembly, "System", "S", isValueType: true)), Op(CilOperation.Pop)],
            "a store of an unknown value" => [array, index, Call(Unknown), Element(CilOperation.StoreArrayElement, Int32)],
            "a store of two values" => [array, Local(CilOperation.LoadLocal, 3), Local(CilOperation.LoadLocal, 3),
                Element(CilOperation.StoreArrayElement, Int32)],
            "a store of a duplicated value" => [array, index, Local(CilOperation.LoadLocal, 3), Op(CilOperation.Duplicate),
                Element(CilOperation.StoreArrayElement, Int32)],
            "a store whose value starts before the loop" => [Op(CilOperation.Add), Element(CilOperation.StoreArrayElement, Int32)],
            "another counter" => [array, Local(CilOperation.LoadLocal, 3), load, Op(CilOperation.Pop)],
            "a counter times a constant" => [array, index, Int(2), Op(CilOperation.Multiply), load, Op(CilOperation.Pop)],
            "a constant from a local" => [array, index, Local(CilOperation.LoadLocal, 3), Op(CilOperation.Add), load, Op(CilOperation.Pop)],
            "a constant of int.MinValue" => [array, index, Int(int.MinValue), Op(CilOperation.Subtract), load, Op(CilOperation.Pop)],
            "a sum of another local" => [array, Local(CilOperation.LoadLocal, 3), Int(2), Op(CilOperation.Add), load, Op(CilOperation.Pop)],
            "a sum started before the loop" => [Int(2), Op(CilOperation.Add), load, Op(CilOperation.Pop)],
            "an array loaded before the loop" => [index, load, Op(CilOperation.Pop)],
            "an array from a constant" => [Op(CilOperation.LoadNull), index, load, Op(CilOperation.Pop)],
            "an array the loop writes" => [Op(CilOperation.LoadNull), Local(CilOperation.StoreLocal, 1), array, index, load, Op(CilOperation.Pop)],
            "an argument the loop writes" => [Op(CilOperation.LoadNull), Local(CilOperation.StoreArgument, 2), Local(CilOperation.LoadArgument, 2),
                index, load, Op(CilOperation.Pop)],
            "an access with nothing before it in the loop" => [Op(CilOperation.Nop), load, Op(CilOperation.Pop)],
            "a branch inside the access" => [array, To(CilOperation.Branch, 4), index, load, Op(CilOperation.Pop)],
            "a branch into the access" => [To(CilOperation.BranchIfTrue, 4), array, index, load, Op(CilOperation.Pop)],
            "an unknown call" => [array, Call(Unknown), load, Op(CilOperation.Pop)],
            "no operand" => [array, index, (CilOperation.LoadArrayElement, new CilOperand.None()), Op(CilOperation.Pop)],
            _ => [array, index, load, Op(CilOperation.Pop)],
        };
        var (body, back) = shape switch
        {
            "an array loaded before the loop" => Loop(code, array),
            "a sum started before the loop" => Loop(code, index),
            _ => Loop(code),
        };
        var addressed = shape == "an array whose address is taken" ? ImmutableHashSet.Create((false, 1)) : null;
        var unproven = shape == "an unproven access" ? body.Instructions.Where(i => i.Operation == CilOperation.LoadArrayElement)
            .Select(i => i.Offset).ToArray() : [];

        Assert.Empty(Find(body, back, addressed, unproven));
    }

    [Fact]
    public void CollaboratorsAndArgumentsAreRequired()
    {
        var (body, back) = Loop([Op(CilOperation.Nop)]);
        var proof = new ArrayBoundsProof(body.Instructions, body.Locals, body.LocalSignatureTypes, []);
        var layout = new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(body);
        ImmutableHashSet<(bool, int)> addressed = [];

        Assert.Throws<ArgumentNullException>(() => new ArrayElementAccessFinder(null!, new SequenceCounterIndexReader(), new Intrinsics()));
        Assert.Throws<ArgumentNullException>(() => new ArrayElementAccessFinder(new ValueStartFinder(new Stack()), null!, new Intrinsics()));
        Assert.Throws<ArgumentNullException>(() => new ArrayElementAccessFinder(new ValueStartFinder(new Stack()),
            new SequenceCounterIndexReader(), null!));
        Assert.Throws<ArgumentNullException>(() => Finder.Find(null!, proof, layout, 1, back, 0, addressed));
        Assert.Throws<ArgumentNullException>(() => Finder.Find(body, null!, layout, 1, back, 0, addressed));
        Assert.Throws<ArgumentNullException>(() => Finder.Find(body, proof, null!, 1, back, 0, addressed));
        Assert.Throws<ArgumentNullException>(() => Finder.Find(body, proof, layout, 1, back, 0, null!));
    }

    private static MethodInstanceModel Method(int id)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        var definition = new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000100 + id),
            new(ValidationTestData.Assembly, 0x02000100), "M" + id, true, signature, 0);
        return new(definition, CliTypeIdentity.Named(ValidationTestData.Assembly, "System", "T", isValueType: false), [], signature);
    }

    // The mark takes the index and the array; any other call has no known effect.
    private sealed class Stack : IStackEffectResolver
    {
        public (int Pops, int Pushes)? Resolve(CilInstruction instruction) =>
            instruction.Operation == CilOperation.Call ? null : CilStackEffects.Of(instruction);
    }

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = RuntimeIntrinsic.InBoundsIndex;
            return method.MetadataToken == 0x06000101;
        }
    }
}
