// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// Every value stored to a narrow local or argument, passed to a narrow parameter or returned as a narrow type is
// found unless it is known to fit: by the instruction that pushed it in the consumer's block (through the consumer's
// prefixes), or by its range across the paths that join before it. A found value carries the conversion that
// truncates it to the declared type, an enum's by its underlying type. Composed of the real stored value reader, fit
// prover and range analysis; each has its own tests.
public sealed class NarrowingCoercionComposedTests
{
    private static readonly AssemblyIdentity Fixture = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity NativeInt = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Fixture, "Fixture", "Owner", isValueType: false);
    private static readonly CliTypeIdentity StoredEnum = CliTypeIdentity.Named(Fixture, "Fixture", "Small", isValueType: true)
        .WithStackStorageType(Type("u1"));
    private static readonly CliTypeIdentity DefinedEnum = CliTypeIdentity.Named(Fixture, "Fixture", "Short", isValueType: true);

    [Fact]
    public void DeclaredValueRangesRejectMissingCollaborators()
    {
        var program = new Program();
        var types = new Enums();
        var declared = new DeclaredValueRanges(program, program, types, new SlotDeclaredTypeReader(new ArgumentTypeReader()));
        Assert.Throws<ArgumentNullException>(() => new DeclaredValueRanges(null!, program, types, new SlotDeclaredTypeReader(new ArgumentTypeReader())));
        Assert.Throws<ArgumentNullException>(() => new DeclaredValueRanges(program, null!, types, new SlotDeclaredTypeReader(new ArgumentTypeReader())));
        Assert.Throws<ArgumentNullException>(() => new DeclaredValueRanges(program, program, null!, new SlotDeclaredTypeReader(new ArgumentTypeReader())));
        Assert.Throws<ArgumentNullException>(() => new DeclaredValueRanges(program, program, types, null!));
        var body = new IntegerCode().Ld(0).Op(CilOperation.Return).Body();
        Assert.Throws<ArgumentNullException>(() => declared.Of(null!, body.Instructions[0]));
        Assert.Throws<ArgumentNullException>(() => declared.Of(body, null!));
    }

    public static TheoryData<string, int, bool> NarrowTypes() => new()
    {
        { "u1", 8, true },
        { "bool", 8, true },
        { "i1", 8, false },
        { "u2", 16, true },
        { "char", 16, true },
        { "i2", 16, false },
        { "stored enum", 8, true },
        { "defined enum", 16, false },
    };

    // ldarg.0; stloc.1 (the local of the type); ldc.i4.0; ret
    [Theory]
    [MemberData(nameof(NarrowTypes))]
    public void AnArgumentStoredToANarrowLocalIsTruncatedToItsType(string type, int bits, bool zeroExtends)
    {
        var body = Typed(new IntegerCode().Arg(0).Store(1).Ld(0).Op(CilOperation.Return).Body([CliValueKind.I4, CliValueKind.I4]),
            locals: [Int32, Named(type)]);

        Assert.Equal([new NarrowingCoercion(1, 0, new(bits, zeroExtends, false, false, false))], Find(body));
    }

    // Each fits a u1 local (or, for the comparison, a bool one): stored as it is.
    public static TheoryData<string> Fitting() =>
    [
        "constant", "conversion", "checked conversion", "comparison", "same local", "narrow argument", "address load",
        "element load", "field load", "entity field load", "unboxed", "call", "entity call", "indirect call",
        "join of constants", "join of loads", "duplicate", "mask", "or", "xor", "nested bitwise", "through a prefix",
        "or across a join", "taken address",
    ];

    [Theory]
    [MemberData(nameof(Fitting))]
    public void AValueKnownToFitIsStoredAsItIs(string shape)
    {
        var code = new IntegerCode();
        _ = shape switch
        {
            "constant" => code.Ld(255),
            "conversion" => code.Arg(0).Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(8, true, false, false, false)),
            "checked conversion" => code.Arg(0).Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(8, true, true, true, false)),
            "comparison" => code.Arg(0).Arg(1).Op(CilOperation.CompareLessThanUnsigned),
            "same local" => code.Load(2),
            "narrow argument" => code.Arg(1),
            "address load" => code.Op(CilOperation.LoadArgumentAddress, 0).Op(CilOperation.LoadObject, Element("u1")),
            "element load" => code.Op(CilOperation.LoadNull).Ld(0).Op(CilOperation.LoadArrayElement, Element("u1")),
            "field load" => code.Op(CilOperation.LoadStaticField, new CilOperand.FieldInstance(new(Field(), Owner, Type("u1")))),
            "entity field load" => code.Op(CilOperation.LoadStaticField, new CilOperand.Entity(Field().Key)),
            "unboxed" => code.Op(CilOperation.LoadNull).Op(CilOperation.UnboxAny, Element("u1")),
            "call" => code.Op(CilOperation.Call, Call("Byte", Type("u1"))),
            "entity call" => code.Op(CilOperation.Call, new CilOperand.Entity(Definition("Byte", Type("u1")).Key)),
            "indirect call" => code.Ld(0).Op(CilOperation.ConvertNativeInt)
                .Op(CilOperation.CallIndirect, new CilOperand.CallSite(new(Type("u1"), []))),
            "join of constants" => code.Arg(0).Go(CilOperation.BranchIfTrue, "one").Ld(7).Go(CilOperation.Branch, "store")
                .Label("one").Ld(200).Label("store"),
            "duplicate" => code.Arg(1).Op(CilOperation.Duplicate).Store(2),
            "join of loads" => code.Arg(0).Go(CilOperation.BranchIfTrue, "one").Ld(48).Go(CilOperation.Branch, "store")
                .Label("one").Op(CilOperation.LoadArgumentAddress, 0).Op(CilOperation.LoadObject, Element("u1")).Label("store"),
            "mask" => code.Arg(0).Ld(127).Op(CilOperation.BitwiseAnd),
            "or" => code.Arg(1).Load(2).Op(CilOperation.BitwiseOr),
            "xor" => code.Arg(1).Ld(3).Op(CilOperation.BitwiseXor),
            "nested bitwise" => code.Arg(1).Arg(1).Op(CilOperation.BitwiseOr).Ld(255).Op(CilOperation.BitwiseAnd)
                .Load(2).Op(CilOperation.BitwiseXor),
            "or across a join" => code.Arg(1).Arg(0).Go(CilOperation.BranchIfTrue, "one").Ld(0).Go(CilOperation.Branch, "or")
                .Label("one").Ld(1).Label("or").Op(CilOperation.BitwiseOr),
            "taken address" => code.Op(CilOperation.LoadLocalAddress, 3).Op(CilOperation.Pop).Arg(0)
                .Go(CilOperation.BranchIfTrue, "one").Load(3).Go(CilOperation.Branch, "store").Label("one").Ld(1).Label("store"),
            _ => code.Op(CilOperation.LoadArgumentAddress, 0).Op(CilOperation.LoadObject, Element("u1"))
                .Op(CilOperation.Constrained, Element("u1")).Op(CilOperation.Call, Call("Pass", Type("u1"), Type("u2"))),
        };
        var body = Typed(code.Store(shape == "comparison" ? 3 : 2).Ld(0).Op(CilOperation.Return)
                .Body([CliValueKind.I4, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4]),
            locals: [Int32, Int32, Type("u1"), Type("bool")], parameters: [Int32, Type("u1"), Int32]);

        Assert.Empty(Find(body));
    }

    // Each may not fit a u1 local: truncated.
    public static TheoryData<string> NotFitting() =>
    [
        "constant", "signed conversion", "wider conversion", "signed local", "wide argument",
        "signed load", "wide field", "wide call", "join with a wide value", "sum", "native int", "not a load",
        "negative or", "wide and", "deep bitwise", "or across a join", "taken address", "word conversion",
        "short conversion", "negative left or",
    ];

    [Theory]
    [MemberData(nameof(NotFitting))]
    public void AValueThatMayNotFitIsTruncated(string shape)
    {
        var code = new IntegerCode();
        _ = shape switch
        {
            "constant" => code.Ld(256),
            "signed conversion" => code.Arg(0).Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(8, false, false, false, false)),
            "wider conversion" => code.Arg(0).Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(16, true, false, false, false)),
            "negative left or" => code.Ld(-1).Arg(1).Op(CilOperation.BitwiseOr),
            "short conversion" => code.Arg(0).Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(16, false, false, false, false)),
            "word conversion" => code.Arg(0).Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(32, true, false, false, false)),
            "signed local" => code.Load(3),
            "wide argument" => code.Arg(0),
            "signed load" => code.Op(CilOperation.LoadArgumentAddress, 0).Op(CilOperation.LoadObject, Element("i1")),
            "wide field" => code.Op(CilOperation.LoadStaticField, new CilOperand.FieldInstance(new(Field(), Owner, Int32))),
            "wide call" => code.Op(CilOperation.Call, Call("Int", Int32)),
            "join with a wide value" => code.Arg(0).Go(CilOperation.BranchIfTrue, "one").Ld(7).Go(CilOperation.Branch, "store")
                .Label("one").Arg(0).Label("store"),
            "sum" => code.Arg(1).Arg(1).Op(CilOperation.Add),
            "native int" => code.Arg(0).Op(CilOperation.ConvertNativeInt),
            "negative or" => code.Arg(1).Ld(-1).Op(CilOperation.BitwiseOr),
            "wide and" => code.Arg(1).Arg(0).Op(CilOperation.BitwiseAnd).Ld(256).Op(CilOperation.BitwiseOr),
            "deep bitwise" => code.Arg(1).Arg(1).Op(CilOperation.BitwiseOr).Arg(1).Op(CilOperation.BitwiseOr).Arg(1)
                .Op(CilOperation.BitwiseOr).Arg(1).Op(CilOperation.BitwiseOr).Arg(1).Op(CilOperation.BitwiseOr),
            "or across a join" => code.Arg(1).Arg(0).Go(CilOperation.BranchIfTrue, "one").Ld(0).Go(CilOperation.Branch, "or")
                .Label("one").Ld(256).Label("or").Op(CilOperation.BitwiseOr),
            "taken address" => code.Op(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop).Arg(0)
                .Go(CilOperation.BranchIfTrue, "one").Load(0).Go(CilOperation.Branch, "store").Label("one").Ld(1).Label("store"),
            _ => code.Op(CilOperation.LoadArgumentAddress, 0).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)),
        };
        var body = Typed(code.Store(2).Ld(0).Op(CilOperation.Return).Body([CliValueKind.I4, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4]),
            locals: [Int32, Int32, Type("u1"), Type("i1")], parameters: [Int32, Type("u1"), Int32]);

        var store = body.Instructions.Single(instruction => instruction.Operation == CilOperation.StoreLocal).Offset;
        Assert.Equal([new NarrowingCoercion(store, 0, new(8, true, false, false, false))], Find(body));
    }

    public static TheoryData<string> Sites() =>
        ["argument", "instance argument", "this", "return", "instance return", "call", "generic call", "virtual call",
            "new object", "indirect call", "unreached"];

    // Each site takes argument 0, an int32, where a u1 is declared (but this, which is no narrow type, and the
    // unreached store, which nothing runs); an instantiated method's own signature declares its narrow return, and a call
    // of a generic method instance passes what its instantiation substitutes (Id<byte>), not the definition's T.
    [Theory]
    [MemberData(nameof(Sites))]
    public void EverySiteThatDeclaresANarrowTypeTruncates(string site)
    {
        var code = new IntegerCode();
        var instance = site is "instance argument" or "this";
        var returns = site == "return" ? Type("u1") : Int32;
        (int Offset, int Slot)? expected = site switch
        {
            "argument" => (code.Arg(0).Op(CilOperation.StoreArgument, 1).Ld(0).Op(CilOperation.Return).Body()
                .Instructions.Length - 3, 0),
            "instance argument" => (code.Arg(1).Op(CilOperation.StoreArgument, 2).Ld(0).Op(CilOperation.Return).Body()
                .Instructions.Length - 3, 0),
            "this" => Unexpected(code.Op(CilOperation.LoadNull).Op(CilOperation.StoreArgument, 0).Ld(0).Op(CilOperation.Return)),
            "return" or "instance return" => (code.Arg(0).Op(CilOperation.Return).Body().Instructions.Length - 1, 0),
            "call" => (code.Ld(1).Arg(0).Ld(2).Op(CilOperation.Call, Call("Three", Int32, Int32, Type("u1"), Int32))
                .Op(CilOperation.Return).Body().Instructions.Length - 2, 1),
            "generic call" => (code.Arg(0).Op(CilOperation.Call, GenericCall()).Op(CilOperation.Return).Body().Instructions.Length - 2, 0),
            "virtual call" => (code.Op(CilOperation.LoadNull).Arg(0).Op(CilOperation.CallVirtual, Call("Virtual", Int32, false, Type("u1")))
                .Op(CilOperation.Return).Body().Instructions.Length - 2, 1),
            "new object" => (code.Arg(0).Op(CilOperation.NewObject, Call(".ctor", CliTypeIdentity.FromStackKind(CliValueKind.Void), false, Type("u1")))
                .Op(CilOperation.Pop).Ld(0).Op(CilOperation.Return).Body().Instructions.Length - 4, 0),
            "indirect call" => (code.Arg(0).Ld(0).Op(CilOperation.ConvertNativeInt)
                .Op(CilOperation.CallIndirect, new CilOperand.CallSite(new(Int32, [Type("u1")]))).Op(CilOperation.Return)
                .Body().Instructions.Length - 2, 0),
            _ => Unexpected(code.Ld(0).Op(CilOperation.Return).Arg(0).Op(CilOperation.StoreLocal, 0).Ld(0).Op(CilOperation.Return)),
        };
        var body = code.Body([CliValueKind.I4]);
        body = body with
        {
            Method = body.Method with
            {
                IsStatic = !instance,
                Signature = new MethodSignatureModel(returns, [Int32, Type("u1"), Int32]),
            },
            LocalSignatureTypes = [Type("u1")],
        };
        if (site == "instance return")
        {
            var instantiated = new MethodSignatureModel(Type("u1"), [Int32, Type("u1"), Int32]);
            body = body with { MethodInstance = new MethodInstanceModel(body.Method, Owner, [], instantiated) };
        }

        Assert.Equal(expected is { } at ? [new NarrowingCoercion(at.Offset, at.Slot, new(8, true, false, false, false))] : [],
            Find(body));

        static (int, int)? Unexpected(IntegerCode code) => null;
    }

    public static TheoryData<string> ProvenByTheProducer() => ["constant", "comparison", "and", "or"];

    // An sbyte local stores a value its producer alone proves fits, with no range analysis to fall back on: the and
    // is at most its lesser operand, the or of 64 and 63 at most 127.
    [Theory]
    [MemberData(nameof(ProvenByTheProducer))]
    public void AValueItsProducerProvesFitsNeedsNoAnalysis(string shape)
    {
        var code = new IntegerCode();
        _ = shape switch
        {
            "constant" => code.Ld(127),
            "comparison" => code.Arg(0).Arg(2).Op(CilOperation.CompareLessThanSigned),
            "and" => code.Arg(1).Ld(127).Op(CilOperation.BitwiseAnd),
            _ => code.Ld(64).Ld(63).Op(CilOperation.BitwiseOr),
        };
        var body = Typed(code.Store(2).Ld(0).Op(CilOperation.Return).Body([CliValueKind.I4, CliValueKind.I4, CliValueKind.I4]),
            locals: [Int32, Int32, Type("i1")], parameters: [Int32, Type("u1"), Int32]);
        var program = new Program();

        Assert.Empty(Find(body, Compose(program,
            new DeclaredValueRanges(program, program, new Enums(), new SlotDeclaredTypeReader(new ArgumentTypeReader())), new Silent())));
    }

    // A value from a join of two constants that fit, where the analysis says nothing: in a method too large for it, or
    // past a branch it finds always taken.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AValueTheAnalysisSaysNothingOfIsTruncated(bool givesUp)
    {
        var code = new IntegerCode();
        if (!givesUp) code.Ld(1).Go(CilOperation.BranchIfTrue, "end");
        var body = Typed(code.Arg(0).Go(CilOperation.BranchIfTrue, "one").Ld(7).Go(CilOperation.Branch, "store")
                .Label("one").Ld(200).Label("store").Store(2).Label("end").Ld(0).Op(CilOperation.Return)
                .Body([CliValueKind.I4, CliValueKind.I4, CliValueKind.I4]),
            locals: [Int32, Int32, Type("u1")]);
        var program = new Program();
        var declared = new DeclaredValueRanges(program, program, new Enums(), new SlotDeclaredTypeReader(new ArgumentTypeReader()));

        var store = body.Instructions.Single(instruction => instruction.Operation == CilOperation.StoreLocal).Offset;
        Assert.Equal([new NarrowingCoercion(store, 0, new(8, true, false, false, false))],
            Find(body, Compose(program, declared, givesUp ? new Silent() : Ranges(declared))));
    }

    private static IReadOnlyList<NarrowingCoercion> Find(CilMethodBody body, NarrowingCoercionFinder? finder = null)
    {
        var program = new Program();
        var validated = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program)
            .Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
        return (finder ?? Finder()).Find(validated);
    }

    private sealed class Silent : IIntegerRangeAnalysis
    {
        public IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>> StacksAt(ValidatedControlFlowGraph controlFlow,
            IReadOnlySet<int> offsets) => ImmutableDictionary<int, ImmutableArray<IntegerRange?>>.Empty;
    }

    private static CilMethodBody Typed(CilMethodBody body, CliTypeIdentity[] locals, CliTypeIdentity[]? parameters = null) =>
        body with
        {
            Method = body.Method with { Signature = new MethodSignatureModel(Int32, [.. parameters ?? [Int32, Int32, Int32]]) },
            LocalSignatureTypes = [.. locals],
        };

    private static CliTypeIdentity Type(string name) => CliTypeIdentity.Primitive(name, CliValueKind.I4);

    private static CliTypeIdentity Named(string type) => type switch
    {
        "stored enum" => StoredEnum,
        "defined enum" => DefinedEnum,
        _ => Type(type),
    };

    private static CilOperand.TypeIdentity Element(string name) => new(Type(name));

    private static FieldDefinitionModel Field() =>
        new(new(Fixture, 0x04000001), new(Fixture, 0x02000003), "Value", CliValueKind.I4, true) { SignatureType = Type("u1") };

    private static MethodDefinitionModel Definition(string name, CliTypeIdentity returns, params CliTypeIdentity[] parameters) =>
        new(new(Fixture, 0x06000002), new(Fixture, 0x02000003), name, true, new MethodSignatureModel(returns, [.. parameters]), 1);

    private static CilOperand.MethodInstance Call(string name, CliTypeIdentity returns, params CliTypeIdentity[] parameters) =>
        Call(name, returns, true, parameters);

    private static CilOperand.MethodInstance Call(string name, CliTypeIdentity returns, bool isStatic, params CliTypeIdentity[] parameters)
    {
        var definition = Definition(name, returns, parameters) with { IsStatic = isStatic, IsVirtual = !isStatic && name != ".ctor" };
        return new(new MethodInstanceModel(definition, Owner, [], definition.Signature));
    }

    // static T Id<T>(T value), called as Id<byte>.
    private static CilOperand.MethodInstance GenericCall()
    {
        var parameter = CliTypeIdentity.GenericParameter(method: true, 0);
        var definition = Definition("Id", parameter, parameter);
        return new(new MethodInstanceModel(definition, Owner, [Type("u1")], new MethodSignatureModel(Type("u1"), [Type("u1")])));
    }

    private static NarrowingCoercionFinder Finder()
    {
        var program = new Program();
        var declared = new DeclaredValueRanges(program, program, new Enums(), new SlotDeclaredTypeReader(new ArgumentTypeReader()));
        return Compose(program, declared, Ranges(declared));
    }

    private static NarrowingCoercionFinder Compose(Program program, IDeclaredValueRanges declared, IIntegerRangeAnalysis ranges) =>
        new(new StoredValueReader(program, new SlotDeclaredTypeReader(new ArgumentTypeReader())), new Enums(),
            new ValueFitProver(declared), ranges);

    private static IntegerRangeAnalysis Ranges(IDeclaredValueRanges? declared = null) =>
        IntegerRangeAnalysisFactory.Create(new StackEffectResolver(new Calls()), declared ?? NoDeclaredValueRanges.Instance);

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }

    // The fixture's field and method, by their keys, declared by a class.
    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "Fixture", "Owner", false, [], []);

        public FieldDefinitionModel GetField(EntityKey key) => Field();

        public MethodDefinitionModel GetMethod(EntityKey key) => Definition("Byte", Type("u1"));
    }

    // The defined enum's underlying type is a short.
    private sealed class Enums : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(new(Fixture, 0x02000004), "Fixture", "Short", true, [], []) { IsEnum = true, EnumUnderlyingType = Type("i2") };
    }
}
