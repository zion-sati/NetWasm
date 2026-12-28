// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The CIL shapes the reduction rewriter folds and the ones it leaves, beyond
// what C# compiles to: a body with no fold, a local folded two ways, Math.Min
// and Max over comparison types that do and do not order the elements, an
// index offset outside the range it takes, and bounds that are not invariant
// expressions of constants, arguments, lengths and unwritten locals.
public sealed class ReductionLoopRewriterTests
{
    private const int Counter = 0;
    private const int Folded = 1;
    private const int Copy = 2;
    private const int Holder = 3;

    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity HolderType = CliTypeIdentity.Named(Assembly, "Fixture", "Holder", isValueType: true);

    public static TheoryData<string, bool> Shapes() => new()
    {
        { "xor", true },
        { "xor with the element first", true },
        { "maximum of uints widened to ulongs, element first", true },
        { "copy only", false },
        { "local folded two ways", false },
        { "maximum of booleans", false },
        { "maximum of truncated longs", false },
        { "maximum of bytes as shorts", false },
        { "maximum of ushorts as uints", true },
        { "maximum of longs as doubles", false },
        { "maximum of ints widened unsigned", false },
        { "maximum of ints widened to longs", true },
        { "a program's own Math.Max", false },
        { "maximum of uints widened to ulongs", true },
        // An eight-byte element loads as signed whatever its sign: the comparison orders it.
        { "maximum of longs as ulongs", true },
        { "maximum of widened ints as doubles", false },
        { "index offset below the range", false },
        { "bound through the counter", false },
        { "bound of a folded local", false },
        { "bound of a struct's method", false },
        { "bound with a multiplication", false },
        { "bound with a nop", false },
        { "address ending the bound", false },
        { "converted counter", false },
        { "counter plus one", false },
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void FoldsOnlyAssociativeReductionsUnderAnInvariantBound(string shape, bool rewritten)
    {
        var body = Shape(shape);

        var result = new ReductionLoopRewriter(new OperandCalledMethodResolver(), new Helpers(), new Helpers(), new IntCounterStepReader(), enabled: true)
            .Rewrite(body);

        Assert.Equal(rewritten, !ReferenceEquals(body, result));
    }

    // x ^= span[i], which IL reads by the span's address, a call of its indexer and a load.
    [Theory]
    [InlineData("a span", true)]
    [InlineData("a read-only span", true)]
    [InlineData("no call", false)]
    [InlineData("a call of an unknown method", false)]
    [InlineData("a method of no definition", false)]
    [InlineData("another method", false)]
    [InlineData("a static method", false)]
    [InlineData("a type of its own", false)]
    [InlineData("a program's own span", false)]
    [InlineData("a span of two types", false)]
    [InlineData("no load", false)]
    [InlineData("a load of no type", false)]
    [InlineData("a load of a float", false)]
    [InlineData("a load of another size", false)]
    public void ASpansElementsAreFoldedThroughItsIndexer(string read, bool folds)
    {
        var signature = new MethodSignatureModel(Int32, [Int32]);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000011), new(Assembly, 0x02000006),
            read == "another method" ? "Get" : "get_Item", read == "a static method", signature, 1);
        var span = CliTypeIdentity.Named(Assembly, read == "a program's own span" ? "Fixture" : "System",
            read == "a read-only span" ? "ReadOnlySpan`1" : "Span`1", isValueType: true);
        var indexer = new MethodInstanceModel(
            read == "a method of no definition" ? null! : definition,
            read == "a type of its own" ? span : CliTypeIdentity.GenericInstantiation(span, read == "a span of two types" ? [Int32, Int32] : [Int32]),
            [], signature);
        CilOperand? loaded = read switch
        {
            "a load of no type" => null,
            "a load of a float" => new CilOperand.TypeIdentity(Primitive("f4", CliValueKind.F4)),
            "a load of another size" => new CilOperand.TypeIdentity(Primitive("i2", CliValueKind.I4)),
            _ => new CilOperand.TypeIdentity(Int32),
        };
        var body = Loop(code => code.Local(CilOperation.LoadLocal, Folded).Local(CilOperation.LoadArgumentAddress, 0).Local(CilOperation.LoadLocal, Counter)
            .Op(read == "no call" ? CilOperation.Nop : CilOperation.Call, read == "a call of an unknown method" ? null : new CilOperand.MethodInstance(indexer))
            .Op(read == "no load" ? CilOperation.Nop : CilOperation.LoadObject, loaded)
            .Op(CilOperation.BitwiseXor).Local(CilOperation.StoreLocal, Folded));

        var result = new ReductionLoopRewriter(new OperandCalledMethodResolver(), new Helpers(), new Helpers(), new IntCounterStepReader(), enabled: true)
            .Rewrite(body);

        Assert.Equal(folds, !ReferenceEquals(body, result));
    }

    // The prefix tests end - i, right after i < end, against the largest minimum count among the loop's folds (xor's 8
    // and Sum32's 32 here). Every test that fails branches to the loop's entry jump, so the jump stays the loop's one way
    // in for the passes after this one, and a later round leaves the guarded loop alone.
    [Fact]
    public void FoldsOnlyFromTheLargestMinimumCountOfTheLoopsFolds()
    {
        var body = Loop(code => Xor(code).Local(CilOperation.LoadLocal, Copy).Element(Int32).Op(CilOperation.Add)
            .Local(CilOperation.StoreLocal, Copy));
        var rewriter = new ReductionLoopRewriter(new OperandCalledMethodResolver(), new Helpers(), new Helpers(), new IntCounterStepReader(), enabled: true);

        var result = rewriter.Rewrite(body);

        var instructions = result.Instructions;
        var entry = instructions.IndexOf(instructions.First(static instruction =>
            instruction.Operation == CilOperation.BranchIfGreaterThanOrEqualSigned));
        var jump = Assert.IsType<CilOperand.BranchTarget>(instructions[entry].Operand);
        (CilOperation, CilOperand)[] expected =
        [
            (CilOperation.LoadArgument, new CilOperand.Index(2)),
            (CilOperation.LoadLocal, new CilOperand.Index(Counter)),
            (CilOperation.Subtract, new CilOperand.None()),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(32)),
            (CilOperation.BranchIfLessThanUnsigned, jump),
        ];
        Assert.Equal(expected, instructions.Skip(entry + 1).Take(5).Select(static instruction => (instruction.Operation, instruction.Operand)));
        var landing = instructions.Single(instruction => instruction.Offset == jump.Offset);
        Assert.Equal(CilOperation.Branch, landing.Operation);
        var test = Assert.IsType<CilOperand.BranchTarget>(landing.Operand).Offset;
        Assert.Single(instructions, instruction => instruction.Operand is CilOperand.BranchTarget { Offset: var target } && target == test);
        Assert.Same(result, rewriter.Rewrite(result));
    }

    // The prefix copies the loop's bound and the array it reads, which keep their call sites (a bound read through a
    // call is that call); the rest of the prefix names no call.
    [Fact]
    public void ThePrefixKeepsTheCallSitesOfWhatItCopies()
    {
        var body = CallSiteStamps.Stamp(Shape("xor"));

        var result = new ReductionLoopRewriter(new OperandCalledMethodResolver(), new Helpers(), new Helpers(), new IntCounterStepReader(), enabled: true)
            .Rewrite(body);

        var bound = body.Instructions.IndexOf(body.Instructions.First(static instruction =>
            instruction is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 2 } }));
        Assert.True(CallSiteStamps.Copies(body, result, bound) > 1);
        Assert.All(Enumerable.Range(0, body.Instructions.Length), index => CallSiteStamps.Copies(body, result, index));
    }

    // After the folds the code goes on past the loop. A counter that code after the loop reads gets end first, as the
    // loop leaves it; one nothing reads after (a foreach's index) keeps only the loop's own two writes, which the loop
    // passes after this one read the loop by.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCounterGetsEndOnlyWhereCodeAfterTheLoopReadsIt(bool read)
    {
        var body = Loop(Xor, after: read ? static code => code.Local(CilOperation.LoadLocal, Counter).Op(CilOperation.Pop) : null);

        var result = new ReductionLoopRewriter(new OperandCalledMethodResolver(), new Helpers(), new Helpers(), new IntCounterStepReader(), enabled: true)
            .Rewrite(body);

        var stores = result.Instructions.Count(static instruction =>
            instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: Counter } });
        Assert.Equal(read ? 3 : 2, stores);
        var exit = result.Instructions.Single(static instruction => instruction.Operation == CilOperation.BranchIfLessThanSigned);
        Assert.Contains(result.Instructions, instruction =>
            instruction is { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var target } } &&
            target == exit.NextOffset);
    }

    // A copy (here of argument 1's element) gets the last element after the folds only where code outside the loop
    // reads it, as the loop leaves it; one nothing reads keeps only the loop's own write. Its array is tested for null
    // and range either way, so the loop runs, and throws, wherever its access would.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACopyGetsTheLastElementOnlyWhereCodeOutsideTheLoopReadsIt(bool read)
    {
        var body = Loop(
            static code => Xor(code).Local(CilOperation.LoadArgument, 1).Local(CilOperation.LoadLocal, Counter)
                .Op(CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(Int32)).Local(CilOperation.StoreLocal, Copy),
            after: read ? static code => code.Local(CilOperation.LoadLocal, Copy).Op(CilOperation.Pop) : null);

        var result = new ReductionLoopRewriter(new OperandCalledMethodResolver(), new Helpers(), new Helpers(), new IntCounterStepReader(), enabled: true)
            .Rewrite(body);

        var instructions = result.Instructions;
        Assert.Equal(read ? 2 : 1, instructions.Count(static instruction =>
            instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: Copy } }));
        Assert.Equal(read ? 3 : 2, instructions.Count(static instruction => instruction.Operation == CilOperation.LoadArrayElement));
        Assert.Contains(Enumerable.Range(1, instructions.Length - 1), index =>
            instructions[index].Operation == CilOperation.BranchIfFalse &&
            instructions[index - 1] is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 1 } });
    }

    [Theory]
    [InlineData("Xor32", 1, 8)]
    [InlineData("Or64", 8, 8)]
    [InlineData("And32", 4, 8)]
    [InlineData("Max32", 2, 16)]
    [InlineData("Sum32", 4, 32)]
    [InlineData("Sum64", 4, 64)]
    [InlineData("Sum64", 8, 256)]
    [InlineData("Min64", 8, 64)]
    public void EachReductionHasItsMinimumCount(string helper, int elementSize, int minimum) =>
        Assert.Equal(minimum, ReductionLoopRewriter.MinimumCount(helper, elementSize));

    [Fact]
    public void OnlyAReductionHasAMinimumCount() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ReductionLoopRewriter.MinimumCount("Fill", 4));

    private static CilMethodBody Shape(string shape) => shape switch
    {
        "xor" => Loop(code => code.Fold(Int32, CilOperation.BitwiseXor)),
        "xor with the element first" => Loop(code => code.Element(Int32).Local(CilOperation.LoadLocal, Folded)
            .Op(CilOperation.BitwiseXor).Local(CilOperation.StoreLocal, Folded)),
        "maximum of uints widened to ulongs, element first" => Loop(code => code.MaximumFirst(Primitive("u4", CliValueKind.I4),
            Primitive("u8", CliValueKind.I8), CilOperation.ConvertInt64Unsigned)),
        "copy only" => Loop(code => code.Element(Int32).Local(CilOperation.StoreLocal, Copy)),
        "local folded two ways" => Loop(code => code.Fold(Int32, CilOperation.BitwiseXor).Fold(Int32, CilOperation.Add)),
        "maximum of booleans" => Loop(code => code.Maximum(Primitive("bool", CliValueKind.I4), Int32)),
        "maximum of truncated longs" => Loop(code => code.Maximum(Primitive("i8", CliValueKind.I8), Int32, CilOperation.ConvertInt32)),
        "maximum of bytes as shorts" => Loop(code => code.Maximum(Primitive("u1", CliValueKind.I4), Primitive("i2", CliValueKind.I4))),
        "maximum of ushorts as uints" => Loop(code => code.Maximum(Primitive("u2", CliValueKind.I4), Primitive("u4", CliValueKind.I4))),
        "maximum of longs as doubles" => Loop(code => code.Maximum(Primitive("i8", CliValueKind.I8), Primitive("f8", CliValueKind.F8))),
        "maximum of ints widened unsigned" => Loop(code => code.Maximum(Int32, Primitive("i8", CliValueKind.I8),
            CilOperation.ConvertInt64Unsigned)),
        "maximum of ints widened to longs" => Loop(code => code.Maximum(Int32, Primitive("i8", CliValueKind.I8),
            CilOperation.ConvertInt64)),
        // A program's own System.Math, such as a polyfill, returns whatever its Max computes.
        "a program's own Math.Max" => Loop(code => code.Maximum(Int32, Primitive("i8", CliValueKind.I8),
            CilOperation.ConvertInt64, new AssemblyIdentity("Program"))),
        "maximum of uints widened to ulongs" => Loop(code => code.Maximum(Primitive("u4", CliValueKind.I4),
            Primitive("u8", CliValueKind.I8), CilOperation.ConvertInt64Unsigned)),
        "maximum of longs as ulongs" => Loop(code => code.Maximum(Primitive("i8", CliValueKind.I8), Primitive("u8", CliValueKind.I8))),
        "maximum of widened ints as doubles" => Loop(code => code.Maximum(Int32, Primitive("f8", CliValueKind.F8),
            CilOperation.ConvertInt64)),
        "index offset below the range" => Loop(code => code
            .Local(CilOperation.LoadLocal, Folded).Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, Counter)
            .Op(CilOperation.LoadInt32, -70_000).Op(CilOperation.Add)
            .Op(CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(Int32))
            .Op(CilOperation.BitwiseXor).Local(CilOperation.StoreLocal, Folded)),
        "bound through the counter" => Loop(Xor, bound => bound
            .Local(CilOperation.LoadArgument, 2).Local(CilOperation.LoadLocal, Counter).Op(CilOperation.Subtract)),
        "bound of a folded local" => Loop(Xor, bound => bound.Local(CilOperation.LoadLocal, Folded)),
        "bound of a struct's method" => Loop(Xor, bound => bound
            .Local(CilOperation.LoadLocalAddress, Holder).Op(CilOperation.Call, new CilOperand.MethodInstance(Get))),
        "bound with a multiplication" => Loop(Xor, bound => bound
            .Local(CilOperation.LoadArgument, 2).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Multiply)),
        "bound with a nop" => Loop(Xor, bound => bound.Local(CilOperation.LoadArgument, 2).Op(CilOperation.Nop)),
        "address ending the bound" => Loop(Xor, bound => bound.Local(CilOperation.LoadArgumentAddress, 2)),
        "converted counter" => Loop(Xor, bound => bound.Op(CilOperation.ConvertInt32).Local(CilOperation.LoadArgument, 2)),
        // for (...; i + 1 < n; ...)
        _ => Loop(Xor, bound => bound.Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.LoadArgument, 2)),
    };

    private static CilBuilder Xor(CilBuilder code) => code.Fold(Int32, CilOperation.BitwiseXor);

    // Holder.Get(), an instance method of a struct local.
    private static readonly MethodInstanceModel Get = new(
        new MethodDefinitionModel(new(Assembly, 0x06000010), new(Assembly, 0x02000003), "Get", false,
            new MethodSignatureModel(Int32, []), 1),
        HolderType, [], new MethodSignatureModel(Int32, []));

    // static void Run(int[] a, int[] b, int n): i = 0; goto test; start: body;
    // i = i + 1; test: if (i < bound) goto start; [after;] return. The bound is n
    // unless given.
    private static CilMethodBody Loop(Func<CilBuilder, CilBuilder> body, Func<CilBuilder, CilBuilder>? bound = null,
        Func<CilBuilder, CilBuilder>? after = null)
    {
        var code = new CilBuilder().Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, Counter)
            .Branch(CilOperation.Branch, "test").Label("start");
        body(code).Local(CilOperation.LoadLocal, Counter).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add)
            .Local(CilOperation.StoreLocal, Counter).Label("test").Local(CilOperation.LoadLocal, Counter);
        (bound ?? (static bound => bound.Local(CilOperation.LoadArgument, 2)))(code);
        code.Branch(CilOperation.BranchIfLessThanSigned, "start");
        var instructions = (after ?? (static code => code))(code).Return().Build();
        var array = CliTypeIdentity.SzArray(Int32);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [array, array, Int32]), 1);
        return new(method, 8, [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4, CliValueKind.ValueType], instructions)
        {
            LocalSignatureTypes = [Int32, Int32, Int32, HolderType],
        };
    }

    private static CliTypeIdentity Primitive(string name, CliValueKind kind) => CliTypeIdentity.Primitive(name, kind);

    private sealed class Helpers : IArrayLoopMethodResolver, ISpanLengthResolver
    {
        public MethodInstanceModel Resolve(string name, CliTypeIdentity element) => Method(name, element);

        public MethodInstanceModel Resolve(MethodInstanceModel indexer) => Method("get_Length", Int32);

        private static MethodInstanceModel Method(string name, CliTypeIdentity type)
        {
            var signature = new MethodSignatureModel(type, []);
            var owner = CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "ArrayLoops", isValueType: false);
            return new(new MethodDefinitionModel(new(Assembly, 0x06000020), new(Assembly, 0x02000004), name, true, signature, 1),
                owner, [], signature);
        }
    }

    private sealed class OperandCalledMethodResolver : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }
}

// The folds the reduction rewriter tests compose, over argument 0's elements at local 0.
internal static class ReductionCil
{
    extension(CilBuilder code)
    {
        // a[i]
        public CilBuilder Element(CliTypeIdentity element) => code.Local(CilOperation.LoadArgument, 0)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(element));

        // x = x op a[i]
        public CilBuilder Fold(CliTypeIdentity element, CilOperation operation) => code.Local(CilOperation.LoadLocal, 1)
            .Element(element).Op(operation).Local(CilOperation.StoreLocal, 1);

        // x = Math.Max(x, [conversion] a[i]) over the comparison type.
        public CilBuilder Maximum(CliTypeIdentity element, CliTypeIdentity comparison, CilOperation? conversion = null,
            AssemblyIdentity? mathOwner = null)
        {
            code.Local(CilOperation.LoadLocal, 1).Element(element);
            if (conversion is { } widening) code.Op(widening);
            return code.Max(comparison, mathOwner);
        }

        // x = Math.Max([conversion] a[i], x) over the comparison type.
        public CilBuilder MaximumFirst(CliTypeIdentity element, CliTypeIdentity comparison, CilOperation conversion) =>
            code.Element(element).Op(conversion).Local(CilOperation.LoadLocal, 1).Max(comparison);

        private CilBuilder Max(CliTypeIdentity comparison, AssemblyIdentity? owner = null)
        {
            var signature = new MethodSignatureModel(comparison, [comparison, comparison]);
            var math = CliTypeIdentity.Named(owner ?? new(CoreLibrary.Name), "System", "Math", isValueType: false);
            var max = new MethodInstanceModel(
                new MethodDefinitionModel(new(new("System.Runtime"), 0x06000030), new(new("System.Runtime"), 0x02000005), "Max", true, signature, 1),
                math, [], signature);
            return code.Op(CilOperation.Call, new CilOperand.MethodInstance(max)).Local(CilOperation.StoreLocal, 1);
        }
    }
}
