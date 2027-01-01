// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// The counted pointer walk versioner over in-memory bodies: `for (i = count; i >= 0; --i) { sum += p.A +
// Unsafe.Add(ref p, 1).A; p = ref Unsafe.Add(ref p, 2); }` gets a tested copy whose two reads are marked, and every walk
// it cannot prove keeps its loop as it is. CountedPointerWalkCompilationTests holds what the copy computes and throws.
public sealed class PointerWalkVersionerTests
{
    private static readonly AssemblyIdentity Assembly = new("PointerWalkVersionerUnitTests");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity NativeInt = CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Test", "Pair", isValueType: true);
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Assembly, "Test", "Other", isValueType: true);
    private static readonly CliTypeIdentity Reference = CliTypeIdentity.ManagedByReference(Pair);
    private static readonly MethodInstanceModel Add = Unsafe(0x06000001, Pair, Int32);
    private static readonly MethodInstanceModel AddOfInt = Unsafe(0x06000001, Int32, Int32);
    private static readonly MethodInstanceModel AddNative = Unsafe(0x06000002, Pair, NativeInt);
    private static readonly MethodInstanceModel NotAdd = Unsafe(0x06000003, Pair, Int32);
    private static readonly MethodInstanceModel NonZero = Unsafe(0x06000004, Pair, Int32);
    private static readonly FieldInstanceModel A = Field(0x04000001, Pair, isStatic: false);
    private static readonly FieldInstanceModel Shared = Field(0x04000002, Pair, isStatic: true);
    private static readonly FieldInstanceModel OtherA = Field(0x04000003, Other, isStatic: false);
    private static readonly MethodDefinitionModel Owner = new(new(Assembly, 0x06000010), new(Assembly, 0x02000001), "Walk",
        true, new MethodSignatureModel(Int64, [Reference, Int32]), 2);

    [Fact]
    public void ACountedWalkGetsATestedCopyWhoseReadsAreMarked()
    {
        var body = Walk("");

        var versioned = Versioner().Rewrite(body);

        Assert.NotSame(body, versioned);
        Assert.Equal(2, versioned.Instructions.Count(static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } && method == NonZero));
    }

    // IL names a field of a struct that is not generic by its definition alone.
    [Theory]
    [InlineData("", 2)]
    [InlineData("a static field", 0)]
    [InlineData("another type's field", 0)]
    public void AFieldNamedByItsDefinitionIsReadAsItsInstanceIs(string shape, int marks)
    {
        var versioned = Versioner().Rewrite(FieldNames.ByDefinition(Walk(shape)));

        Assert.Equal(marks, versioned.Instructions.Count(static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } && method == NonZero));
    }

    // The copy keeps each walk instruction's call site: its calls of Unsafe.Add are the walk's.
    [Fact]
    public void TheCopyKeepsTheWalksCallSites()
    {
        var body = CallSiteStamps.Stamp(Walk(""));

        var versioned = Versioner().Rewrite(body);

        // The walk runs from its head, after the jump to its condition, to its branch back.
        var head = body.Instructions.IndexOf(body.Instructions.First(static instruction => instruction.Operation == CilOperation.Branch)) + 1;
        var back = body.Instructions.IndexOf(body.Instructions.First(static instruction =>
            instruction.Operation == CilOperation.BranchIfGreaterThanOrEqualSigned));
        Assert.Equal(Enumerable.Range(0, body.Instructions.Length).Select(index => index >= head && index <= back ? 2 : 1),
            Enumerable.Range(0, body.Instructions.Length).Select(index => CallSiteStamps.Copies(body, versioned, index)));
    }

    // The copy reports the walk's lines: each marked address reports the original address's offset, not that of the
    // entry branch the copy is spliced in for.
    [Fact]
    public void TheCopyReportsTheWalksLines()
    {
        var body = Walk("");

        var versioned = Versioner().Rewrite(body).Instructions;

        var marks = Enumerable.Range(1, versioned.Length - 1).Where(index =>
            versioned[index].Operand is CilOperand.MethodInstance { Value: var method } && method == NonZero).ToArray();
        Assert.Equal(2, marks.Length);
        Assert.All(marks, mark => Assert.Contains(body.Instructions, original => original.Offset == versioned[mark - 1].LineOffset &&
            original.Operation == versioned[mark - 1].Operation && original.Operand == versioned[mark - 1].Operand));
    }

    // A read of the whole element marks its address as a field read does, and nops an earlier rewrite left between an
    // address and its load do not hide the read.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AReadOfTheWholeElementOrAfterNopsIsMarked(bool wholeElement, bool nops)
    {
        var versioned = Versioner().Rewrite(Walk("", wholeElement, nops));

        Assert.Equal(2, versioned.Instructions.Count(static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } && method == NonZero));
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("a throw in the body")]
    [InlineData("a jump into the body")]
    [InlineData("a second store to the counter")]
    [InlineData("an address-taken counter")]
    [InlineData("a read after the update")]
    [InlineData("the reference passed on")]
    [InlineData("a read at a computed offset")]
    [InlineData("a read at a negative offset")]
    [InlineData("an offset another method adds")]
    [InlineData("a native-int offset")]
    [InlineData("an offset over another type")]
    [InlineData("an address not loaded")]
    [InlineData("a load of another type")]
    [InlineData("a static field")]
    [InlineData("another type's field")]
    public void AWalkItCannotProveStaysAsItIs(string shape)
    {
        var body = Walk(shape);

        Assert.Same(body, Versioner(enabled: shape != "disabled").Rewrite(body));
    }

    [Fact]
    public void ItRejectsMissingCollaboratorsAndBodies()
    {
        Assert.Throws<ArgumentNullException>(() => Versioner().Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() => new PointerWalkVersioner(null!, new Methods(), new Structs(), new Structs(), true));
        Assert.Throws<ArgumentNullException>(() => new PointerWalkVersioner(new Intrinsics(), null!, new Structs(), new Structs(), true));
        Assert.Throws<ArgumentNullException>(() => new PointerWalkVersioner(new Intrinsics(), new Methods(), null!, new Structs(), true));
        Assert.Throws<ArgumentNullException>(() => new PointerWalkVersioner(new Intrinsics(), new Methods(), new Structs(), null!, true));
    }

    // i in local 0, p in local 1, sum in local 2, a spare reference in local 3; start is argument 0 and count argument
    // 1. The shape's extra use of p goes after the reads, or after the update for a read there.
    private static CilMethodBody Walk(string shape, bool wholeElement = false, bool nops = false)
    {
        var code = new CilBuilder()
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadArgument, 1).Local(CilOperation.StoreLocal, 0);
        if (shape == "a jump into the body") code.Local(CilOperation.LoadArgument, 1).Branch(CilOperation.BranchIfTrue, "second");
        code.Branch(CilOperation.Branch, "condition")
            .Label("head")
            .Local(CilOperation.LoadLocal, 2).Local(CilOperation.LoadLocal, 1);
        if (nops) code.Op(CilOperation.Nop).Op(CilOperation.Nop);
        Read(code, wholeElement);
        code.Op(CilOperation.Add).Local(CilOperation.StoreLocal, 2)
            .Label("second")
            .Local(CilOperation.LoadLocal, 2).Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 1)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(Add));
        Read(code, wholeElement);
        code.Op(CilOperation.Add).Local(CilOperation.StoreLocal, 2);
        Use(code, shape);
        code.Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Call, new CilOperand.MethodInstance(Add))
            .Local(CilOperation.StoreLocal, 1);
        if (shape == "a read after the update") code.Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadField, new CilOperand.FieldInstance(A)).Op(CilOperation.Pop);
        code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Subtract).Local(CilOperation.StoreLocal, 0)
            .Label("condition").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 0)
            .Branch(CilOperation.BranchIfGreaterThanOrEqualSigned, "head")
            .Local(CilOperation.LoadLocal, 2).Return();
        return new(Owner, 4, [CliValueKind.I4, CliValueKind.ManagedAddress, CliValueKind.I8, CliValueKind.ManagedAddress], code.Build())
        {
            LocalSignatureTypes = [Int32, Reference, Int64, Reference],
        };
    }

    private static void Read(CilBuilder code, bool wholeElement)
    {
        if (wholeElement)
        {
            code.Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Pair)).Op(CilOperation.Pop).Op(CilOperation.LoadInt32, 0)
                .Op(CilOperation.ConvertInt64);
        }
        else
        {
            code.Op(CilOperation.LoadField, new CilOperand.FieldInstance(A));
        }
    }

    private static void Use(CilBuilder code, string shape)
    {
        switch (shape)
        {
            case "a throw in the body":
                code.Op(CilOperation.LoadNull).Op(CilOperation.Throw);
                return;
            case "an address-taken counter":
                code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop);
                return;
            case "a second store to the counter":
                code.Op(CilOperation.LoadInt32, 3).Local(CilOperation.StoreLocal, 0);
                return;
            case "the reference passed on":
                code.Local(CilOperation.LoadLocal, 1).Local(CilOperation.StoreLocal, 3);
                return;
            case "a read at a computed offset":
                Offset(code, new CilOperand.Index(0), Add, CilOperation.LoadLocal);
                return;
            case "a read at a negative offset":
                Offset(code, new CilOperand.ConstantI4(-1), Add);
                return;
            case "an offset another method adds":
                Offset(code, new CilOperand.ConstantI4(1), NotAdd);
                return;
            case "a native-int offset":
                Offset(code, new CilOperand.ConstantI4(1), AddNative);
                return;
            case "an offset over another type":
                Offset(code, new CilOperand.ConstantI4(1), AddOfInt);
                return;
            case "an address not loaded":
                code.Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Call, new CilOperand.MethodInstance(Add))
                    .Op(CilOperation.Pop);
                return;
            case "a load of another type":
                code.Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Op(CilOperation.Pop);
                return;
            case "a static field":
                code.Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadField, new CilOperand.FieldInstance(Shared)).Op(CilOperation.Pop);
                return;
            case "another type's field":
                code.Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadField, new CilOperand.FieldInstance(OtherA)).Op(CilOperation.Pop);
                return;
        }
    }

    // `ldloc p; <offset>; call add; ldfld A; pop`
    private static void Offset(CilBuilder code, CilOperand offset, MethodInstanceModel add,
        CilOperation load = CilOperation.LoadInt32) =>
        code.Local(CilOperation.LoadLocal, 1).Op(load, offset).Op(CilOperation.Call, new CilOperand.MethodInstance(add))
            .Op(CilOperation.LoadField, new CilOperand.FieldInstance(A)).Op(CilOperation.Pop);

    private static PointerWalkVersioner Versioner(bool enabled = true) => new(new Intrinsics(), new Methods(), new Structs(), new Structs(), enabled);

    // Unsafe.Add<element>(ref element, offset), or another method of that shape.
    private static MethodInstanceModel Unsafe(int token, CliTypeIdentity element, CliTypeIdentity offset)
    {
        var reference = CliTypeIdentity.ManagedByReference(element);
        var signature = new MethodSignatureModel(reference, [reference, offset]);
        var definition = new MethodDefinitionModel(new(Assembly, token), new(Assembly, 0x02000002), "Add", true, signature, 1);
        return new(definition, CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "Unsafe", isValueType: false),
            [element], signature);
    }

    private static FieldInstanceModel Field(int token, CliTypeIdentity owner, bool isStatic) =>
        new(new(new(Assembly, token), new(Assembly, 0x02000003), "A", CliValueKind.I8, isStatic), owner, Int64);

    // Unsafe.Add (0x06000001 and its native-int overload 0x06000002) is the intrinsic; 0x06000003 is a method that is not.
    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            var add = method.MetadataToken is 0x06000001 or 0x06000002;
            intrinsic = add ? RuntimeIntrinsic.UnsafeAdd : default;
            return add;
        }
    }

    // The structs whose fields the walks read, each field of a type of its own token.
    private sealed class Structs : ITypeRepository, IFieldRepository
    {
        private static readonly FieldInstanceModel[] s_fields = [A, Shared, OtherA];

        // Each struct's definition has its first field's number.
        public FieldDefinitionModel GetField(EntityKey key) =>
            s_fields.Single(field => field.Definition.Key == key).Definition with { DeclaringType = new(Assembly, Declaring(key)) };

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            new(key, "Test", key.MetadataToken == Declaring(OtherA.Definition.Key) ? "Other" : "Pair", true, [], []);

        private static int Declaring(EntityKey field) => field == OtherA.Definition.Key ? 0x02000004 : 0x02000003;
    }

    private sealed class Methods : IVectorLoopMethodResolver
    {
        public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane) =>
            method == VectorLoopMethod.NonZeroAddress ? NonZero : NotAdd;
    }
}
