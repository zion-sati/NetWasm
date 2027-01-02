// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

// StaticArrayLengthReader gives the length of the array a static readonly field holds where its type's static constructor
// stores a new array of a constant length in it before running anything else, once.
public sealed class StaticArrayLengthReaderTests
{
    private static readonly EntityKey Constructor = new(Assembly, 0x0600ffff);
    private static readonly EntityKey First = new(Assembly, 0x04000001);
    private static readonly EntityKey Second = new(Assembly, 0x04000002);
    private static readonly EntityKey Foreign = new(Assembly, 0x04000003);

    [Fact]
    public void AnArrayOfAConstantLengthStoredFirstIsKnown()
    {
        var reader = Reader(Array(0), Store(First), Nop, Array(256), Store(Second), I(CilOperation.Return));

        Assert.Equal(0, reader.Read(First));
        Assert.Equal(256, reader.Read(Second));
    }

    // Each of these runs nothing before the array's store.
    [Fact]
    public void ConstantsMayBeStoredBefore()
    {
        var reader = Reader(
            Int(1), I(CilOperation.ConvertInt64), Store(Second),
            Int(1), I(CilOperation.ConvertInt64Unsigned), Store(Second),
            I(CilOperation.LoadInt64, new CilOperand.ConstantI8(1)), Store(Second),
            I(CilOperation.LoadFloat32, new CilOperand.ConstantF4(1)), Store(Second),
            I(CilOperation.LoadFloat64, new CilOperand.ConstantF8(1)), Store(Second),
            I(CilOperation.LoadNull), Store(Second),
            I(CilOperation.LoadString, new CilOperand.UserString("s")), Store(Second),
            Array(3), Store(First), I(CilOperation.Return));

        Assert.Equal(3, reader.Read(First));
        Assert.Null(reader.Read(Second));
    }

    // A call, or a store that starts another type's constructor, may read the field while it is null.
    [Fact]
    public void NothingIsKnownOfAFieldStoredAfterOtherCodeRan()
    {
        Assert.Null(Reader(I(CilOperation.Call, new CilOperand.MethodInstance(Method())), Array(0), Store(First)).Read(First));
        Assert.Null(Reader(Int(1), Store(Foreign), Array(0), Store(First)).Read(First));
    }

    // As `Handed<int>.Items = new int[64]` in the static constructor of Handed<T>: Handed<string>.Items stays null, and the
    // store starts the static constructor of Handed<int>.
    [Fact]
    public void AStoreInAnotherInstantiationsFieldTellsNothingOfThisOnes()
    {
        Assert.Null(Reader(Array(64), StoreInAnother(First), I(CilOperation.Return)).Read(First));
        Assert.Null(Reader(Array(64), StoreInAnother(Second), Array(2), Store(First), I(CilOperation.Return)).Read(First));
        Assert.Equal(2, Reader(Array(2), Store(First), Array(64), StoreInAnother(Second), I(CilOperation.Return)).Read(First));
    }

    [Fact]
    public void AStoreOrAnAddressOfTheFieldLaterLeavesItUnknown()
    {
        Assert.Null(Reader(Array(0), Store(First), I(CilOperation.Call), Array(1), Store(First)).Read(First));
        Assert.Null(Reader(Array(0), Store(First), I(CilOperation.LoadStaticFieldAddress, new CilOperand.Entity(First)), I(CilOperation.Pop)).Read(First));
        Assert.Equal(0, Reader(Array(0), Store(First), I(CilOperation.LoadStaticFieldAddress, new CilOperand.Entity(Second)), I(CilOperation.Pop)).Read(First));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(null)]
    public void TheLengthMustBeAConstantAnArrayCanHave(int? length) =>
        Assert.Null(Reader(length is { } count ? Int(count) : I(CilOperation.LoadNull), I(CilOperation.NewArray), Store(First)).Read(First));

    // No valid constructor starts so, and the reader still says nothing of it.
    [Fact]
    public void AnArrayWithoutALengthIsUnknown() => Assert.Null(Reader(I(CilOperation.NewArray), Store(First)).Read(First));

    // The array is an argument of nothing here, but it is not what the store takes.
    [Fact]
    public void TheStoreMustTakeTheArray() =>
        Assert.Null(Reader(Array(0), I(CilOperation.LoadNull), Store(First)).Read(First));

    // A later branch may bring another array to the store.
    [Fact]
    public void AStoreABranchEntersIsUnknown() =>
        Assert.Null(Reader(Array(0), Store(First), I(CilOperation.Branch, new CilOperand.BranchTarget(2))).Read(First));

    [Fact]
    public void OnlyAReadonlyStaticFieldKeepsItsArray()
    {
        Assert.Null(Reader(Facts(readOnly: false), Array(0), Store(First)).Read(First));
        Assert.Null(Reader(Facts(isStatic: false), Array(0), Store(First)).Read(First));
    }

    [Fact]
    public void ATypeWithoutADecodedConstructorTellsNothing()
    {
        var none = Facts();
        none.HasInitializer = false;
        Assert.Null(new StaticArrayLengthReader(none, none, none, none, new BranchTargetFinder(), OwnFields.Instance).Read(First));
        Assert.Null(new StaticArrayLengthReader(none, none, none, new NoBodies(), new BranchTargetFinder(), OwnFields.Instance).Read(First));
        var undecoded = Facts();
        Assert.Null(new StaticArrayLengthReader(undecoded, undecoded, undecoded, new NoBodies(), new BranchTargetFinder(), OwnFields.Instance).Read(First));
    }

    [Fact]
    public void EachTypeIsReadOnce()
    {
        var facts = Facts();
        var reader = Reader(facts, Array(7), Store(First), Array(8), Store(Second));
        Assert.Equal(7, reader.Read(First));
        facts.Bodies.Clear();
        Assert.Equal(8, reader.Read(Second));
    }

    [Fact]
    public void NeedsEveryCollaborator()
    {
        var facts = Facts();
        var targets = new BranchTargetFinder();
        Assert.Throws<ArgumentNullException>("fields", () => new StaticArrayLengthReader(null!, facts, facts, facts, targets, OwnFields.Instance));
        Assert.Throws<ArgumentNullException>("types", () => new StaticArrayLengthReader(facts, null!, facts, facts, targets, OwnFields.Instance));
        Assert.Throws<ArgumentNullException>("methods", () => new StaticArrayLengthReader(facts, facts, null!, facts, targets, OwnFields.Instance));
        Assert.Throws<ArgumentNullException>("methodBodies", () => new StaticArrayLengthReader(facts, facts, facts, null!, targets, OwnFields.Instance));
        Assert.Throws<ArgumentNullException>("branchTargets", () => new StaticArrayLengthReader(facts, facts, facts, facts, null!, OwnFields.Instance));
        Assert.Throws<ArgumentNullException>("ownFields", () => new StaticArrayLengthReader(facts, facts, facts, facts, targets, null!));
        Assert.Null(UnreadStaticArrayLengths.Instance.Read(First));
    }

    private static StaticArrayLengthReader Reader(params CilInstruction[][] parts) => Reader(Facts(), parts);

    private static StaticArrayLengthReader Reader(MethodFacts facts, params CilInstruction[][] parts)
    {
        facts.Bodies[Constructor] = Body([.. parts.SelectMany(static part => part)
            .Select(static (instruction, offset) => instruction with { Offset = offset, NextOffset = offset + 1 })]);
        return new(facts, facts, facts, facts, new BranchTargetFinder(), OwnFields.Instance);
    }

    private static MethodFacts Facts(bool isStatic = true, bool readOnly = true)
    {
        var facts = new MethodFacts { HasInitializer = true };
        facts.Fields[First] = new(First, TypeKey, "First", CliValueKind.ManagedReference, isStatic) { IsInitOnly = readOnly };
        facts.Fields[Second] = new(Second, TypeKey, "Second", CliValueKind.ManagedReference, true) { IsInitOnly = true };
        facts.Fields[Foreign] = new(Foreign, new(Assembly, 0x02000009), "Foreign", CliValueKind.I4, true) { IsInitOnly = true };
        return facts;
    }

    private static readonly CilInstruction[] Nop = I(CilOperation.Nop);

    private static CilInstruction[] Array(int length) => [.. Int(length), .. I(CilOperation.NewArray)];

    private static CilInstruction[] Int(int value) => I(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction[] Store(EntityKey field) => I(CilOperation.StoreStaticField, new CilOperand.Entity(field));

    private static CilInstruction[] StoreInAnother(EntityKey field) =>
        I(CilOperation.StoreStaticField, new CilOperand.FieldInstance(new(Facts().Fields[field],
            CliTypeIdentity.GenericInstantiation(Owner, [CliTypeIdentity.Primitive("int32", CliValueKind.I4, true)]), Owner)));

    private static CilInstruction[] I(CilOperation operation, CilOperand? operand = null) => [Instruction(0, operation, operand)];

    // The type's fields are its own where they are named by their definition.
    private sealed class OwnFields : IOwnStaticFieldClassifier
    {
        internal static readonly OwnFields Instance = new();

        public bool Classify(MethodDefinitionModel constructor, CliTypeIdentity? instantiation, CilInstruction access)
        {
            Assert.Equal(Constructor, constructor.Key);
            Assert.Null(instantiation);
            return access.Operand is CilOperand.Entity { Key: var field } && field != Foreign;
        }
    }

    private sealed class NoBodies : ICalleeMethodBodyReader
    {
        public bool TryReadMethodBody(MethodDefinitionModel method, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CilMethodBody? body)
        {
            body = null;
            return false;
        }

        public bool TryReadMethodBody(MethodInstanceModel method, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CilMethodBody? body) =>
            throw new InvalidOperationException("A static constructor is read by its definition.");
    }
}
