// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// SpanHelpers.Memmove calls whose length the body fixes at 0 or 4 to 128 bytes become cpblk, in bodies built here
// for Run(ref byte destination, ref byte source, int count): the length a constant or a literal's Length behind
// conversions, sums, products, shifts, dups and locals every reaching store gives one value. Lengths of 1 to 3 or over
// 128 bytes, lengths a parameter or two stores decide, other methods named Memmove and a disabled rule keep the call.
public sealed class KnownLengthMemmoveRewriterTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly CliTypeIdentity SpanHelpers = CliTypeIdentity.Named(CoreLib, "System", "SpanHelpers", isValueType: false);
    private static readonly CliTypeIdentity Buffer = CliTypeIdentity.Named(CoreLib, "System", "Buffer", isValueType: false);
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity NativeInt = CliTypeIdentity.Primitive("u", CliValueKind.NativeInt);
    private static readonly CliTypeIdentity Double = CliTypeIdentity.Primitive("r8", CliValueKind.F8);
    private static readonly CilOperand StaticCount = new CilOperand.FieldInstance(new FieldInstanceModel(
        new(new(Assembly, 0x04000001), new(Assembly, 0x02000002), "s_count", CliValueKind.I4, true) { SignatureType = Int32 },
        SpanHelpers, Int32));

    public static TheoryData<string, bool> Lengths() => new()
    {
        { "16", true },
        { "0", true },
        { "1", false },
        { "3", false },
        { "4", true },
        { "128", true },
        { "129", false },
        { "-1", false },
        { "int64 16", true },
        { "int64 over int.MaxValue", false },
        { "through conv.i", true },
        { "through conv.i8 and conv.u", true },
        { "through conv.u8", true },
        { "through conv.i4", true },
        { "through conv.u4", true },
        { "through conv.ovf.u", true },
        { "through conv.ovf.u4", true },
        { "through conv.u2", false },
        { "sum", true },
        { "checked sum", true },
        { "unsigned checked sum", true },
        { "sum over int.MaxValue", false },
        { "product", true },
        { "checked product", true },
        { "unsigned checked product", true },
        { "product of the count", false },
        { "shift", true },
        { "shift by 31", false },
        { "shift by the count", false },
        { "shift of the count", false },
        { "dup", true },
        { "local", true },
        { "local stored in another block", true },
        { "local two stores agree on", true },
        { "local two stores disagree on", false },
        { "local whose address is taken", false },
        { "local never stored", false },
        { "local a loop adds to", false },
        { "literal's Length", true },
        { "literal's Length through a local", true },
        { "literal's Length through callvirt", true },
        { "literal of 1 char's Length", false },
        { "Length of a local holding two literals", false },
        { "another string method", false },
        { "Length of no literal", false },
        { "pushed ahead of a branch's arms", true },
        { "pushed ahead of a branch's arms the call starts after", true },
        { "two arms push the same value", true },
        { "two arms push different values", false },
        { "literal stored after a branch's arms", true },
        { "pushed ahead of a loop", false },
        { "pushed ahead of a block no path reaches", true },
        { "pushed ahead of more branches than followed", false },
        { "pushed ahead of a prefix", false },
        { "argument", false },
        { "chain deeper than followed", false },
        { "other value", false },
    };

    [Theory]
    [MemberData(nameof(Lengths))]
    public void CopiesALengthTheBodyFixesAsCpblk(string length, bool copied)
    {
        var body = Body([Int32, NativeInt, Int64, String, Double], code => Length(Addresses(code), length).Op(CilOperation.Call, Memmove()).Return());

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(copied, rewritten.Instructions.Any(static instruction => instruction.Operation == CilOperation.CopyBlock));
        Assert.Equal(!copied, rewritten.Instructions.Any(static instruction => instruction.Operation == CilOperation.Call &&
            instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Memmove" }));
        Assert.Equal(body.Instructions.Length, rewritten.Instructions.Length);
        if (!copied)
        {
            Assert.Same(body, rewritten);
        }
    }

    [Fact]
    public void LeavesTheOperandsAndOffsetsAsTheyWere()
    {
        var body = Body([], code => Addresses(code).Op(CilOperation.LoadInt32, 16).Op(CilOperation.ConvertNativeUInt)
            .Op(CilOperation.Call, Memmove()).Return());

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(
            body.Instructions.Select(static instruction => (instruction.Offset, instruction.NextOffset, instruction.Operation == CilOperation.Call
                ? CilOperation.CopyBlock
                : instruction.Operation)),
            rewritten.Instructions.Select(static instruction => (instruction.Offset, instruction.NextOffset, instruction.Operation)));
        Assert.IsType<CilOperand.None>(rewritten.Instructions[^2].Operand);
    }

    // The walk back through joins stops after as many blocks as it follows, even where the value it would reach is one
    // an earlier call's length already valued: the first call reads the dup's copy through a local, and the second the
    // copy left on the stack ahead of more arms than are followed.
    [Fact]
    public void StopsAtMoreJoinsThanItFollowsForAValueItKnows()
    {
        var body = Body([Int32, NativeInt], code =>
        {
            Addresses(code).Op(CilOperation.LoadInt32, 16).Op(CilOperation.ConvertNativeUInt).Op(CilOperation.Duplicate)
                .Local(CilOperation.StoreLocal, 1);
            Addresses(code).Local(CilOperation.LoadLocal, 1).Op(CilOperation.Call, Memmove());
            return Arms(code, 20).Op(CilOperation.Call, Memmove()).Return();
        });

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(
            [CilOperation.CopyBlock, CilOperation.Call],
            rewritten.Instructions.Where(static instruction => instruction.Operation is CilOperation.CopyBlock or CilOperation.Call)
                .Select(static instruction => instruction.Operation));
    }

    [Fact]
    public void CopiesEachKnownCallOfMany()
    {
        var body = Body([], code =>
        {
            Addresses(code).Op(CilOperation.LoadInt32, 8).Op(CilOperation.ConvertNativeUInt).Op(CilOperation.Call, Memmove());
            Addresses(code).Op(CilOperation.LoadInt32, 2).Op(CilOperation.ConvertNativeUInt).Op(CilOperation.Call, Memmove());
            return Addresses(code).Op(CilOperation.LoadInt32, 64).Op(CilOperation.ConvertNativeUInt).Op(CilOperation.Call, Memmove())
                .Return();
        });

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(
            [CilOperation.CopyBlock, CilOperation.Call, CilOperation.CopyBlock],
            rewritten.Instructions.Where(static instruction => instruction.Operation is CilOperation.CopyBlock or CilOperation.Call)
                .Select(static instruction => instruction.Operation));
    }

    public static TheoryData<string> OtherCalls() =>
    [
        "Buffer.Memmove",
        "two parameters",
        "an int32 length",
        "a generic Memmove",
        "an instance Memmove",
        "callvirt",
        "another name",
        "prefixed",
    ];

    [Theory]
    [MemberData(nameof(OtherCalls))]
    public void KeepsOtherCalls(string call)
    {
        var body = Body([], code =>
        {
            Addresses(code).Op(CilOperation.LoadInt32, 16).Op(CilOperation.ConvertNativeUInt);
            return (call switch
            {
                "Buffer.Memmove" => code.Op(CilOperation.Call, Memmove(owner: Buffer)),
                "two parameters" => code.Op(CilOperation.Pop).Op(CilOperation.Call, Memmove(
                    MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedAddress, CliValueKind.ManagedAddress))),
                "an int32 length" => code.Op(CilOperation.ConvertInt32).Op(CilOperation.Call, Memmove(
                    MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedAddress, CliValueKind.ManagedAddress, CliValueKind.I4))),
                "a generic Memmove" => code.Op(CilOperation.Call, Memmove(arity: 1)),
                "an instance Memmove" => code.Op(CilOperation.Call, Memmove(isStatic: false)),
                "callvirt" => code.Op(CilOperation.CallVirtual, Memmove()),
                "another name" => code.Op(CilOperation.Call, Memmove(name: "Copy")),
                _ => code.Op(CilOperation.Volatile).Op(CilOperation.Call, Memmove()),
            }).Return();
        });

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void KeepsACallNoPathReaches()
    {
        var body = Body([], code => code.Branch(CilOperation.Branch, "end").Op(CilOperation.LoadArgument, new CilOperand.Index(0))
            .Op(CilOperation.LoadArgument, new CilOperand.Index(1)).Op(CilOperation.LoadInt32, 16).Op(CilOperation.ConvertNativeUInt)
            .Op(CilOperation.Call, Memmove()).Label("end").Return());

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void KeepsEveryCallWhenDisabled()
    {
        var body = Body([], code => Addresses(code).Op(CilOperation.LoadInt32, 16).Op(CilOperation.ConvertNativeUInt)
            .Op(CilOperation.Call, Memmove()).Return());

        Assert.Same(body, Rewriter(enabled: false).Rewrite(body));
    }

    [Fact]
    public void KeepsABodyWithoutMemmove()
    {
        var body = Body([], static code => code.Op(CilOperation.LoadInt32, 16).Op(CilOperation.Pop).Return());

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    // A body too large to follow store by store, or a load whose stores include a value it was entered with, reads no
    // value from its local; a constant on the stack still counts.
    [Theory]
    [InlineData("unresolved", false)]
    [InlineData("entered", false)]
    [InlineData("unresolved constant", true)]
    public void ReadsNoValueFromLocalsWithoutResolvedStores(string stores, bool copied)
    {
        var body = Body([NativeInt], code =>
        {
            Addresses(code).Op(CilOperation.LoadInt32, 16).Op(CilOperation.ConvertNativeUInt).Local(CilOperation.StoreLocal, 0);
            return (stores == "unresolved constant"
                ? code.Op(CilOperation.LoadInt32, 16).Op(CilOperation.ConvertNativeUInt)
                : code.Local(CilOperation.LoadLocal, 0)).Op(CilOperation.Call, Memmove()).Return();
        });
        IReachingStores reaching = stores == "entered" ? new FixedStores([ReachingStores.Entry]) : new FixedStores(null);

        var rewritten = Rewriter(stores: reaching).Rewrite(body);

        Assert.Equal(copied, rewritten.Instructions.Any(static instruction => instruction.Operation == CilOperation.CopyBlock));
    }

    [Fact]
    public void RejectsNulls()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var called = new OperandCalledMethodResolver();
        var lengths = KnownLengthAnalyzerFactory.Create(Stacks(), called);
        Assert.Throws<ArgumentNullException>(() => new KnownLengthCallFinder(null!, called, lengths));
        Assert.Throws<ArgumentNullException>(() => new KnownLengthCallFinder(graphs, null!, lengths));
        Assert.Throws<ArgumentNullException>(() => new KnownLengthCallFinder(graphs, called, null!));
        Assert.Throws<ArgumentNullException>(() => new KnownLengthCallFinder(graphs, called, lengths).Find(null!, "Memmove"));
        Assert.Throws<ArgumentNullException>(() => new KnownLengthCallFinder(graphs, called, lengths).Find(Body([], static code => code.Return()), null!));
        Assert.Throws<ArgumentNullException>(() => new KnownLengthMemmoveRewriter(null!, true));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    // Locals: 0 int, 1 nuint, 2 long, 3 string, 4 double (never followed).
    private static CilBuilder Length(CilBuilder code, string length) => length switch
    {
        "16" => Native(code, 16),
        "0" => Native(code, 0),
        "1" => Native(code, 1),
        "3" => Native(code, 3),
        "4" => Native(code, 4),
        "128" => Native(code, 128),
        "129" => Native(code, 129),
        "-1" => Native(code, -1),
        "int64 16" => code.Op(CilOperation.LoadInt64, 16).Op(CilOperation.ConvertNativeUInt),
        "int64 over int.MaxValue" => code.Op(CilOperation.LoadInt64, 1L << 32).Op(CilOperation.ConvertNativeUInt),
        "through conv.i" => code.Op(CilOperation.LoadInt32, 16).Op(CilOperation.ConvertNativeInt),
        "through conv.i8 and conv.u" => code.Op(CilOperation.LoadInt32, 16).Op(CilOperation.ConvertInt64).Op(CilOperation.ConvertNativeUInt),
        "through conv.u8" => code.Op(CilOperation.LoadInt32, 16).Op(CilOperation.ConvertInt64Unsigned).Op(CilOperation.ConvertNativeUInt),
        "through conv.i4" => code.Op(CilOperation.LoadInt64, 16).Op(CilOperation.ConvertInt32).Op(CilOperation.ConvertNativeUInt),
        "through conv.u4" => code.Op(CilOperation.LoadInt64, 16).Op(CilOperation.ConvertInt32Unsigned).Op(CilOperation.ConvertNativeUInt),
        "through conv.ovf.u" => code.Op(CilOperation.LoadInt64, 16).Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(0, true, true, false, true)),
        "through conv.ovf.u4" => code.Op(CilOperation.LoadInt64, 16).Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(32, true, true, false, false))
            .Op(CilOperation.ConvertNativeUInt),
        "through conv.u2" => code.Op(CilOperation.LoadInt32, 16).Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(16, true, false, false, false))
            .Op(CilOperation.ConvertNativeUInt),
        "sum" => Binary(code, 8, 8, CilOperation.Add),
        "checked sum" => Binary(code, 8, 8, CilOperation.AddChecked),
        "unsigned checked sum" => Binary(code, 8, 8, CilOperation.AddCheckedUnsigned),
        "sum over int.MaxValue" => Binary(code, int.MaxValue, 1, CilOperation.Add),
        "product" => Binary(code, 8, 2, CilOperation.Multiply),
        "checked product" => Binary(code, 8, 2, CilOperation.MultiplyChecked),
        "unsigned checked product" => Binary(code, 8, 2, CilOperation.MultiplyCheckedUnsigned),
        "product of the count" => code.Op(CilOperation.LoadArgument, new CilOperand.Index(2)).Op(CilOperation.LoadInt32, 2)
            .Op(CilOperation.Multiply).Op(CilOperation.ConvertNativeUInt),
        "shift" => Binary(code, 1, 4, CilOperation.ShiftLeft),
        "shift by 31" => Binary(code, 0, 31, CilOperation.ShiftLeft),
        "shift by the count" => code.Op(CilOperation.LoadInt32, 1).Op(CilOperation.LoadArgument, new CilOperand.Index(2))
            .Op(CilOperation.ShiftLeft).Op(CilOperation.ConvertNativeUInt),
        "shift of the count" => code.Op(CilOperation.LoadArgument, new CilOperand.Index(2)).Op(CilOperation.LoadInt32, 4)
            .Op(CilOperation.ShiftLeft).Op(CilOperation.ConvertNativeUInt),
        "dup" => code.Op(CilOperation.LoadInt32, 16).Op(CilOperation.Duplicate).Op(CilOperation.Add).Op(CilOperation.ConvertNativeUInt),
        "local" => Native(code, 16).Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocal, 1),
        "local stored in another block" => Native(code, 16).Local(CilOperation.StoreLocal, 1).Branch(CilOperation.Branch, "next")
            .Label("next").Local(CilOperation.LoadLocal, 1),
        "local two stores agree on" => Branches(code, 16, 16),
        "local two stores disagree on" => Branches(code, 16, 8),
        "local whose address is taken" => Native(code, 16).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop).Local(CilOperation.LoadLocal, 1),
        "local never stored" => code.Local(CilOperation.LoadLocal, 1),
        "local a loop adds to" => code.Op(CilOperation.LoadInt32, 16).Local(CilOperation.StoreLocal, 0).Label("loop")
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 0).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Op(CilOperation.LoadArgument, new CilOperand.Index(2)).Branch(CilOperation.BranchIfTrue, "loop")
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.ConvertNativeUInt),
        "literal's Length" => Literal(code.Op(CilOperation.LoadString, new CilOperand.UserString("abcdefgh"))),
        "literal's Length through a local" => Literal(code.Op(CilOperation.LoadString, new CilOperand.UserString("abcdefgh"))
            .Local(CilOperation.StoreLocal, 3).Local(CilOperation.LoadLocal, 3)),
        "literal's Length through callvirt" => code.Op(CilOperation.LoadString, new CilOperand.UserString("abcdefgh"))
            .Op(CilOperation.CallVirtual, StringMethod("get_Length")).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Multiply)
            .Op(CilOperation.ConvertNativeUInt),
        "literal of 1 char's Length" => Literal(code.Op(CilOperation.LoadString, new CilOperand.UserString("a"))),
        "Length of a local holding two literals" => Literal(code.Op(CilOperation.LoadString, new CilOperand.UserString("abcd"))
            .Local(CilOperation.StoreLocal, 3).Op(CilOperation.LoadArgument, new CilOperand.Index(2)).Branch(CilOperation.BranchIfTrue, "read")
            .Op(CilOperation.LoadString, new CilOperand.UserString("abcdefgh")).Local(CilOperation.StoreLocal, 3)
            .Label("read").Local(CilOperation.LoadLocal, 3)),
        "another string method" => code.Op(CilOperation.LoadString, new CilOperand.UserString("abcdefgh"))
            .Op(CilOperation.Call, StringMethod("GetHashCode")).Op(CilOperation.ConvertNativeUInt),
        "Length of no literal" => Literal(code.Op(CilOperation.LoadNull)),
        "pushed ahead of a branch's arms" => Arms(Native(code, 16), 1).Op(CilOperation.Nop),
        "pushed ahead of a branch's arms the call starts after" => Arms(Native(code, 16), 1),
        "two arms push the same value" => code.Op(CilOperation.LoadArgument, new CilOperand.Index(2)).Branch(CilOperation.BranchIfTrue, "second")
            .Op(CilOperation.LoadInt32, 16).Branch(CilOperation.Branch, "read").Label("second").Op(CilOperation.LoadInt32, 16)
            .Label("read").Op(CilOperation.ConvertNativeUInt),
        "two arms push different values" => code.Op(CilOperation.LoadArgument, new CilOperand.Index(2)).Branch(CilOperation.BranchIfTrue, "second")
            .Op(CilOperation.LoadInt32, 16).Branch(CilOperation.Branch, "read").Label("second").Op(CilOperation.LoadInt32, 8)
            .Label("read").Op(CilOperation.ConvertNativeUInt),
        "literal stored after a branch's arms" => Literal(Arms(code.Op(CilOperation.LoadString, new CilOperand.UserString("abcdefgh")), 1)
            .Op(CilOperation.Nop).Local(CilOperation.StoreLocal, 3).Local(CilOperation.LoadLocal, 3)),
        "pushed ahead of a loop" => Native(code, 16).Label("loop").Op(CilOperation.LoadArgument, new CilOperand.Index(2))
            .Branch(CilOperation.BranchIfTrue, "loop"),
        "pushed ahead of a block no path reaches" => Native(code, 16).Branch(CilOperation.Branch, "join")
            .Op(CilOperation.LoadInt32, 8).Op(CilOperation.ConvertNativeUInt).Label("join"),
        "pushed ahead of more branches than followed" => Arms(Native(code, 16), 20),
        // A prefix, whose stack effect the walk does not read, ends it where the value it looks for is on top.
        "pushed ahead of a prefix" => Native(code, 16).Op(CilOperation.Volatile).Op(CilOperation.LoadStaticField, StaticCount)
            .Op(CilOperation.Pop),
        "argument" => code.Op(CilOperation.LoadArgument, new CilOperand.Index(2)).Op(CilOperation.ConvertNativeUInt),
        "chain deeper than followed" => Deep(code.Op(CilOperation.LoadInt32, 16), 40).Op(CilOperation.ConvertNativeUInt),
        _ => code.Op(CilOperation.LoadInt32, 16).Op(CilOperation.LoadInt32, 3).Op(CilOperation.RemainderUnsigned)
            .Op(CilOperation.ConvertNativeUInt),
    };

    private static CilBuilder Native(CilBuilder code, int value) =>
        code.Op(CilOperation.LoadInt32, value).Op(CilOperation.ConvertNativeUInt);

    private static CilBuilder Binary(CilBuilder code, int left, int right, CilOperation operation) =>
        code.Op(CilOperation.LoadInt32, left).Op(CilOperation.LoadInt32, right).Op(operation).Op(CilOperation.ConvertNativeUInt);

    private static CilBuilder Branches(CilBuilder code, int first, int second) =>
        code.Op(CilOperation.LoadArgument, new CilOperand.Index(2)).Branch(CilOperation.BranchIfTrue, "second")
            .Op(CilOperation.LoadInt32, first).Local(CilOperation.StoreLocal, 0).Branch(CilOperation.Branch, "read")
            .Label("second").Op(CilOperation.LoadInt32, second).Local(CilOperation.StoreLocal, 0)
            .Label("read").Local(CilOperation.LoadLocal, 0).Op(CilOperation.ConvertNativeUInt);

    // A string's Length, in chars, times 2: the bytes Buffer.Memmove<char> copies.
    private static CilBuilder Literal(CilBuilder code) =>
        code.Op(CilOperation.Call, StringMethod("get_Length")).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Multiply)
            .Op(CilOperation.ConvertNativeUInt);

    // Arms of `if (count) {} else {}` that keep what is on the stack, one after another.
    private static CilBuilder Arms(CilBuilder code, int count)
    {
        for (var arm = 0; arm < count; arm++)
        {
            code.Op(CilOperation.LoadArgument, new CilOperand.Index(2)).Branch(CilOperation.BranchIfTrue, $"else{arm}")
                .Op(CilOperation.Nop).Branch(CilOperation.Branch, $"join{arm}").Label($"else{arm}").Op(CilOperation.Nop)
                .Label($"join{arm}");
        }
        return code;
    }

    private static CilBuilder Deep(CilBuilder code, int conversions)
    {
        for (var conversion = 0; conversion < conversions; conversion++)
        {
            code.Op(CilOperation.ConvertInt32);
        }
        return code;
    }

    private static CilBuilder Addresses(CilBuilder code) =>
        code.Op(CilOperation.LoadArgument, new CilOperand.Index(0)).Op(CilOperation.LoadArgument, new CilOperand.Index(1));

    private static CilOperand.MethodInstance Memmove(
        MethodSignatureModel? signature = null, CliTypeIdentity? owner = null, int arity = 0, bool isStatic = true, string name = "Memmove")
    {
        signature ??= MethodSignatureModel.Create(
            CliValueKind.Void, CliValueKind.ManagedAddress, CliValueKind.ManagedAddress, CliValueKind.NativeInt);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000010), new(Assembly, 0x02000020), name, isStatic, signature, 1)
        {
            GenericArity = arity,
        };
        return new(new MethodInstanceModel(definition, owner ?? SpanHelpers, arity == 0 ? [] : [Int32], signature));
    }

    private static CilOperand.MethodInstance StringMethod(string name)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000020), new(Assembly, 0x02000030), name, false, signature, 1);
        return new(new MethodInstanceModel(definition, String, [], signature));
    }

    private static KnownLengthMemmoveRewriter Rewriter(bool enabled = true, IReachingStores? stores = null) =>
        new(new KnownLengthCallFinder(new ControlFlowGraphBuilderFactory().Create(), new OperandCalledMethodResolver(),
            new KnownLengthAnalyzer(Stacks(), stores ?? new ReachingStores(StoredSlots.Locals), new AddressTakenLocalFinder(),
                new StringLengthCallClassifier(new OperandCalledMethodResolver()))), enabled);

    private static ITypedStackValidator Stacks()
    {
        var program = new Program();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
    }

    private static CilMethodBody Body(CliTypeIdentity[] locals, Func<CilBuilder, CilBuilder> write)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedAddress, CliValueKind.ManagedAddress, CliValueKind.I4), 1);
        return new(method, 8, [.. locals.Select(static local => local.StackKind)], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [.. locals],
        };
    }

    private sealed class FixedStores(ImmutableArray<int>? stores) : IReachingStores
    {
        public IReadOnlyDictionary<int, ImmutableArray<int>>? Resolve(ControlFlowGraph graph, IReadOnlySet<int> slots) =>
            stores is { } fixedStores
                ? graph.Blocks.SelectMany(static block => block.Instructions)
                    .Where(static instruction => instruction.Operation == CilOperation.LoadLocal)
                    .ToDictionary(static instruction => instruction.Offset, _ => fixedStores)
                : null;
    }

    private sealed class OperandCalledMethodResolver : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }

    private sealed class Program : ITypeDefinitionResolver, IFieldRepository, ITypeRepository, IMethodRepository
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
