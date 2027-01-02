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

// Counted loops' proven element accesses read through references the loop moves at its head, set before the loop.
public sealed class ArrayAddressInductionWriterTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);

    // Locals: 0 the counter, 1 an int array, 2 another int, 3 a long.
    private static CilMethodBody Body(params (CilOperation Operation, CilOperand Operand)[] code)
    {
        var owner = new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000001), new(ValidationTestData.Assembly, 0x02000001),
            "Loops", true, MethodSignatureModel.Create(CliValueKind.Void), 0);
        var body = new CilMethodBody(owner, 4, [CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.I8],
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))]);
        return body with { ArrayBoundsProof = new(body.Instructions, body.Locals, body.LocalSignatureTypes, []) };
    }

    private static (CilOperation, CilOperand) Element(CilOperation operation, CliTypeIdentity element) =>
        (operation, new CilOperand.TypeIdentity(element));

    // do { _ = a[i]; i++; } while (i != 0), entered at its head.
    private static readonly CilMethodBody DoWhile = Body(
        Op(CilOperation.Nop), Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 1), Local(CilOperation.LoadLocal, 0),
        Element(CilOperation.LoadArrayElement, Int32), Op(CilOperation.Pop), Local(CilOperation.LoadLocal, 0), Int(1), Op(CilOperation.Add),
        Local(CilOperation.StoreLocal, 0), Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return));

    private static readonly InnermostLoop DoWhileLoop = new(1, 11, 1, []);
    private static readonly LoopCounter Counter = new(0, 6, 9, 1);
    private static readonly ArrayElementAccess DoWhileAccess = new(2, 3, 3, 4, 0, ArrayElementAccessKind.Load, Int32, (false, 1));

    private static readonly string[] DoWhileRewritten =
    [
        "Nop", "LoadLocal 1", "Call GetArrayDataReference<primitive:i4>", "LoadLocal 0", "Call Add<primitive:i4>", "LoadInt32 -1",
        "Call Add<primitive:i4>", "StoreLocal 4",
        "LoadLocal 4", "LoadInt32 1", "Call Add<primitive:i4>", "StoreLocal 4", "Nop",
        "LoadLocal 4", "Call Of<primitive:i4>", "LoadObject primitive:i4", "Pop",
        "LoadLocal 0", "LoadInt32 1", "Add", "StoreLocal 0", "LoadLocal 0", "BranchIfTrue 8", "Return",
    ];

    [Fact]
    public void ALoopEnteredAtItsHeadSetsItsReferenceAfterTheInstructionBefore()
    {
        var writer = Writer(new Loops(new CountedLoop(DoWhileLoop, [Counter])), new Accesses((0, [DoWhileAccess])));

        var induction = writer.Write(DoWhile, [])!;

        Assert.Equal(DoWhileRewritten, Render(induction.Body));
        Assert.Equal([new(2, 2)], induction.UnprovenDataReferences);
        Assert.Equal(DoWhile.MaxStack + 3, induction.Body.MaxStack);
        Assert.Equal([.. DoWhile.Locals, CliValueKind.ManagedAddress], induction.Body.Locals);
        Assert.Equal([.. DoWhile.LocalSignatureTypes, CliTypeIdentity.ManagedByReference(Int32)], induction.Body.LocalSignatureTypes);
        Assert.Null(induction.Body.ArrayBoundsProof);
    }

    [Fact]
    public void ALoopEnteredAtItsConditionSetsItsReferencesBeforeTheJumpThereAndRedirectsOtherJumps()
    {
        var body = Body(
            Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 21), To(CilOperation.Branch, 21),
            Local(CilOperation.LoadLocal, 1), Local(CilOperation.LoadLocal, 0), Int(1), Op(CilOperation.Add),
            Element(CilOperation.LoadArrayElement, Int32), Op(CilOperation.Pop),
            Local(CilOperation.LoadArgument, 0), Local(CilOperation.LoadLocal, 0), Local(CilOperation.LoadLocal, 3),
            Element(CilOperation.StoreArrayElement, Int64),
            Local(CilOperation.LoadLocal, 1), Local(CilOperation.LoadLocal, 0), Element(CilOperation.LoadArrayElementAddress, Int32),
            Op(CilOperation.Pop),
            Local(CilOperation.LoadLocal, 0), Int(1), Op(CilOperation.Add), Local(CilOperation.StoreLocal, 0),
            Local(CilOperation.LoadLocal, 0), Local(CilOperation.LoadLocal, 1), Op(CilOperation.LoadArrayLength), Op(CilOperation.ConvertInt32),
            To(CilOperation.BranchIfLessThanSigned, 3), Op(CilOperation.Return));
        var lengthReads = new LengthReads((false, 1));
        var writer = Writer(new Loops(new CountedLoop(new(3, 25, 21, [1]), [new(0, 17, 20, 1)])), new Accesses((0,
        [
            new(3, 4, 6, 7, 1, ArrayElementAccessKind.Load, Int32, (false, 1)),
            new(9, 10, 10, 12, 0, ArrayElementAccessKind.Store, Int64, (true, 0)),
            new(13, 14, 14, 15, 0, ArrayElementAccessKind.Address, Int32, (false, 1)),
        ])), lengthReads: lengthReads);

        var induction = writer.Write(body, [])!;

        Assert.Equal(
        [
            "LoadLocal 0", "BranchIfTrue 2",
            "LoadLocal 1", "Call GetArrayDataReference<primitive:i4>", "LoadLocal 0", "Call Add<primitive:i4>", "LoadInt32 -1",
            "Call Add<primitive:i4>", "StoreLocal 4",
            "LoadArgument 0", "Call GetArrayDataReference<primitive:i8>", "LoadLocal 0", "Call Add<primitive:i8>", "LoadInt32 -1",
            "Call Add<primitive:i8>", "StoreLocal 5",
            "Branch 42",
            "LoadLocal 4", "LoadInt32 1", "Call Add<primitive:i4>", "StoreLocal 4",
            "LoadLocal 5", "LoadInt32 1", "Call Add<primitive:i8>", "StoreLocal 5",
            "LoadLocal 4", "LoadInt32 1", "Call Add<primitive:i4>", "Call Of<primitive:i4>", "LoadObject primitive:i4", "Pop",
            "LoadLocal 5", "Call Of<primitive:i8>", "LoadLocal 3", "StoreObject primitive:i8",
            "LoadLocal 4", "Call Of<primitive:i4>", "Pop",
            "LoadLocal 0", "LoadInt32 1", "Add", "StoreLocal 0",
            "LoadLocal 0", "LoadLocal 1", "LoadArrayLength", "ConvertInt32", "BranchIfLessThanSigned 17", "Return",
        ], Render(induction.Body));
        // The condition reads the int array's length first, not the long array's.
        Assert.Equal([new(10, 9)], induction.UnprovenDataReferences);
        Assert.Equal([(21, 25, (false, 1)), (21, 25, (true, 0))], lengthReads.Asked);
    }

    // Both accesses of the local's array read through the one reference; the argument's has its own.
    [Fact]
    public void ASkippedReferencesAccessesStay()
    {
        var body = Body(
            Op(CilOperation.Nop),
            Local(CilOperation.LoadLocal, 1), Local(CilOperation.LoadLocal, 0), Element(CilOperation.LoadArrayElement, Int32), Op(CilOperation.Pop),
            Local(CilOperation.LoadLocal, 1), Local(CilOperation.LoadLocal, 0), Element(CilOperation.LoadArrayElementAddress, Int32), Op(CilOperation.Pop),
            Local(CilOperation.LoadArgument, 0), Local(CilOperation.LoadLocal, 0), Element(CilOperation.LoadArrayElement, Int32), Op(CilOperation.Pop),
            Local(CilOperation.LoadLocal, 0), Int(1), Op(CilOperation.Add), Local(CilOperation.StoreLocal, 0),
            Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return));
        var writer = Writer(new Loops(new CountedLoop(new(1, 18, 1, []), [new(0, 13, 16, 1)])), new Accesses((0,
        [
            new(1, 2, 2, 3, 0, ArrayElementAccessKind.Load, Int32, (false, 1)),
            new(5, 6, 6, 7, 0, ArrayElementAccessKind.Address, Int32, (false, 1)),
            new(9, 10, 10, 11, 0, ArrayElementAccessKind.Load, Int32, (true, 0)),
        ])));

        var induction = writer.Write(body, [1])!;

        Assert.Equal(
        [
            "Nop", "LoadArgument 0", "Call GetArrayDataReference<primitive:i4>", "LoadLocal 0", "Call Add<primitive:i4>", "LoadInt32 -1",
            "Call Add<primitive:i4>", "StoreLocal 4",
            "LoadLocal 4", "LoadInt32 1", "Call Add<primitive:i4>", "StoreLocal 4",
            "LoadLocal 1", "LoadLocal 0", "LoadArrayElement primitive:i4", "Pop",
            "LoadLocal 1", "LoadLocal 0", "LoadArrayElementAddress primitive:i4", "Pop",
            "LoadLocal 4", "Call Of<primitive:i4>", "LoadObject primitive:i4", "Pop",
            "LoadLocal 0", "LoadInt32 1", "Add", "StoreLocal 0", "LoadLocal 0", "BranchIfTrue 8", "Return",
        ], Render(induction.Body));
        Assert.Equal([new(2, 9)], induction.UnprovenDataReferences);
        Assert.Null(writer.Write(body, [1, 9]));
    }

    public static TheoryData<string> Untouched() =>
    [
        "no bounds proof", "a stale bounds proof", "a protected region", "no loop", "a loop without counters", "a long counter",
        "no access", "no advance at the head",
    ];

    [Theory]
    [MemberData(nameof(Untouched))]
    public void BodyIsLeftAlone(string shape)
    {
        var body = shape switch
        {
            "no bounds proof" => DoWhile with { ArrayBoundsProof = null },
            "a stale bounds proof" => DoWhile with { ArrayBoundsProof = DoWhile.ArrayBoundsProof! with { Instructions = [] } },
            "a protected region" => DoWhile with { ExceptionRegions = [Catch(1, 2, 3, 1)] },
            _ => DoWhile,
        };
        CountedLoop[] loops = shape switch
        {
            "no loop" => [],
            "a loop without counters" => [new(DoWhileLoop, [])],
            "a long counter" => [new(DoWhileLoop, [Counter with { Local = 3 }])],
            _ => [new(DoWhileLoop, [Counter])],
        };
        var writer = Writer(new Loops(loops), new Accesses((0, shape == "no access" ? [] : [DoWhileAccess])),
            new HeadAdvance(shape != "no advance at the head"));

        Assert.Null(writer.Write(body, []));
    }

    [Fact]
    public void OneCounterPerLoopTheFirstWithAccesses()
    {
        var accesses = new Accesses((2, []), (0, [DoWhileAccess]));
        var writer = Writer(new Loops(new CountedLoop(DoWhileLoop, [Counter with { Local = 2 }, Counter, Counter with { Local = 3 }])), accesses);

        Assert.Equal(DoWhileRewritten, Render(writer.Write(DoWhile, [])!.Body));
        Assert.Equal([2, 0], accesses.Asked);
    }

    [Fact]
    public void ALoopWhoseRewriteWouldTouchAnEarlierOnesInstructionsIsLeftAlone()
    {
        var writer = Writer(new Loops(new CountedLoop(DoWhileLoop, [Counter]), new CountedLoop(DoWhileLoop, [Counter])),
            new Accesses((0, [DoWhileAccess])));

        Assert.Equal(DoWhileRewritten, Render(writer.Write(DoWhile, [])!.Body));
    }

    [Fact]
    public void CollaboratorsAndArgumentsAreRequired()
    {
        var layouts = new MethodBranchLayoutReader(new NonFallthroughEntryFinder());
        var addressed = new AddressTakenVariableFinder();
        var loops = new Loops();
        var accesses = new Accesses();
        var headAdvance = new HeadAdvance(true);
        var lengthReads = new LengthReads();
        var methods = new Methods();

        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionWriter(null!, addressed, loops, accesses, headAdvance, lengthReads, methods));
        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionWriter(layouts, null!, loops, accesses, headAdvance, lengthReads, methods));
        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionWriter(layouts, addressed, null!, accesses, headAdvance, lengthReads, methods));
        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionWriter(layouts, addressed, loops, null!, headAdvance, lengthReads, methods));
        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionWriter(layouts, addressed, loops, accesses, null!, lengthReads, methods));
        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionWriter(layouts, addressed, loops, accesses, headAdvance, null!, methods));
        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionWriter(layouts, addressed, loops, accesses, headAdvance, lengthReads, null!));
        Assert.Throws<ArgumentNullException>(() => Writer(loops, accesses).Write(null!, []));
        Assert.Throws<ArgumentNullException>(() => Writer(loops, accesses).Write(DoWhile, null!));
    }

    private static ArrayAddressInductionWriter Writer(
        Loops loops, Accesses accesses, HeadAdvance? headAdvance = null, LengthReads? lengthReads = null) =>
        new(new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new AddressTakenVariableFinder(), loops, accesses, headAdvance ?? new HeadAdvance(true),
            lengthReads ?? new LengthReads(), new Methods());

    private static string[] Render(CilMethodBody body) =>
    [
        .. body.Instructions.Select(instruction => instruction.Operand switch
        {
            CilOperand.Index { Value: var index } => $"{instruction.Operation} {index}",
            CilOperand.ConstantI4 { Value: var value } => $"{instruction.Operation} {value}",
            CilOperand.BranchTarget { Offset: var target } => $"{instruction.Operation} {target}",
            CilOperand.MethodInstance { Value: var method } => $"{instruction.Operation} {method.Definition.Name}",
            CilOperand.TypeIdentity { Value: var type } => $"{instruction.Operation} {type.CanonicalName}",
            _ => instruction.Operation.ToString(),
        }),
    ];

    private sealed class Loops(params CountedLoop[] loops) : ICountedLoopFinder
    {
        public ImmutableArray<CountedLoop> Find(CilMethodBody body, MethodBranchLayout layout, IReadOnlySet<(bool Argument, int Index)> addressed) =>
            [.. loops];
    }

    // Each counter's accesses.
    private sealed class Accesses(params (int Counter, ArrayElementAccess[] Accesses)[] found) : IArrayElementAccessFinder
    {
        public List<int> Asked { get; } = [];

        public ImmutableArray<ArrayElementAccess> Find(CilMethodBody body, ArrayBoundsProof proof, MethodBranchLayout layout, int head, int back,
            int counter, IReadOnlySet<(bool Argument, int Index)> addressed)
        {
            Asked.Add(counter);
            return [.. found.Single(entry => entry.Counter == counter).Accesses];
        }
    }

    private sealed class HeadAdvance(bool proves) : IHeadAdvanceProver
    {
        public bool Proves(MethodBranchLayout layout, InnermostLoop loop, LoopCounter counter, ImmutableArray<ArrayElementAccess> accesses) => proves;
    }

    // The variables whose length the condition reads first.
    private sealed class LengthReads(params (bool Argument, int Index)[] read) : IEntryLengthReadProver
    {
        public List<(int Entry, int Back, (bool, int) Variable)> Asked { get; } = [];

        public bool Proves(ImmutableArray<CilInstruction> instructions, int entry, int back, (bool Argument, int Index) variable)
        {
            Asked.Add((entry, back, variable));
            return read.Contains(variable);
        }
    }

    private sealed class Methods : IVectorLoopMethodResolver
    {
        public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane)
        {
            var signature = MethodSignatureModel.Create(CliValueKind.Void);
            var definition = new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000100), new(ValidationTestData.Assembly, 0x02000100),
                $"{method.Name}<{lane.CanonicalName}>", true, signature, 0);
            return new(definition, CliTypeIdentity.Named(ValidationTestData.Assembly, "System", "T", isValueType: false), [], signature);
        }
    }
}
