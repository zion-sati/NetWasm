// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.CalleeAnswers;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

// struct Builder { int count; Segment segment; long wide; byte small; object item; ... }, struct Segment { int start, length; },
// struct View { ref Builder first; int extent, version; } and
// struct Union { [FieldOffset(0)] int low; [FieldOffset(2)] int high; };
// class Basket { int stock; long weight; object goods; Segment part; } and static int Run(int) with the locals Builder,
// Builder, int, int, Union and long, and where the test asks for objects two Baskets; and the methods Run calls.
internal static class FieldLocalsKit
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Fixture", "Owner", false);
    private static readonly CliTypeIdentity Builder = CliTypeIdentity.Named(Assembly, "Fixture", "Builder", true);
    private static readonly CliTypeIdentity SegmentType = CliTypeIdentity.Named(Assembly, "Fixture", "Segment", true);
    private static readonly CliTypeIdentity Union = CliTypeIdentity.Named(Assembly, "Fixture", "Union", true);
    private static readonly CliTypeIdentity View = CliTypeIdentity.Named(Assembly, "Fixture", "View", true);
    private static readonly CliTypeIdentity Address = CliTypeIdentity.ManagedByReference(Builder);
    internal static readonly CliTypeIdentity Basket = CliTypeIdentity.Named(Assembly, "Fixture", "Basket", false);
    private static readonly Dictionary<EntityKey, FieldDefinitionModel> Declared = [];
    private static int _arms;

    internal static readonly CilOperand Count = Field(1, 1, "count", Int32);
    internal static readonly CilOperand Segment = Field(2, 1, "segment", SegmentType);
    internal static readonly CilOperand Wide = Field(3, 1, "wide", Int64);
    internal static readonly CilOperand Small = Field(4, 1, "small", CliTypeIdentity.Primitive("u1", CliValueKind.I4));
    internal static readonly CilOperand Item = Field(5, 1, "item", CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference));
    internal static readonly CilOperand Start = Field(6, 2, "start", Int32);
    internal static readonly CilOperand Length = Field(7, 2, "length", Int32);
    internal static readonly CilOperand Low = Field(8, 3, "low", Int32, 0);
    internal static readonly CilOperand High = Field(9, 3, "high", Int32, 2);

    internal static readonly CilOperand Native = Field(10, 1, "native", CliTypeIdentity.FromStackKind(CliValueKind.NativeInt));
    internal static readonly CilOperand Reference = Field(11, 1, "reference", Address);
    internal static readonly CilOperand Values = Field(12, 1, "values", View);
    internal static readonly CilOperand First = Field(13, 5, "first", Address);
    internal static readonly CilOperand Extent = Field(14, 5, "extent", Int32);
    internal static readonly CilOperand Version = Field(15, 5, "version", Int32);
    internal static readonly CilOperand Stock = Field(16, 6, "stock", Int32);
    internal static readonly CilOperand Weight = Field(17, 6, "weight", Int64);
    internal static readonly CilOperand Goods = Field(18, 6, "goods", CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference));
    internal static readonly CilOperand Part = Field(19, 6, "part", SegmentType);
    internal static readonly CilOperand StructType = new CilOperand.TypeIdentity(Builder);

    internal static readonly EntityKey Caught = new(Assembly, 0x02000004);

    internal static Facts Fields { get; } = new();

    internal static IControlFlowGraphBuilder Graphs { get; } = new ControlFlowGraphBuilderFactory().Create();

    internal static ITypedStackValidator Stacks { get; } =
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(Fields, Fields, Fields);

    internal static FieldPathComparer Paths { get; } = new(Fields);

    internal static StructFieldUseReader Uses { get; } = new(Graphs, new StackEffectResolver(new Calls()), new Calls(),
        new AccessedFieldReader(Fields), new Parts(), new ReversePostorderPlacer());

    // A method that stores its argument, a struct's address, away, one that only takes it, and one that is done with an
    // address it stored when it returns.
    internal static MethodInstanceModel Keeper { get; } = Method(20);

    internal static MethodInstanceModel Harmless { get; } = Method(21);

    internal static MethodInstanceModel Grower { get; } = Method(22);

    // new Basket(), and one whose constructor stores the object away; and a method that stores the object it takes away and
    // one that only takes it.
    internal static MethodInstanceModel Make { get; } = Constructor(23);

    internal static MethodInstanceModel Register { get; } = Constructor(24);

    internal static MethodInstanceModel Stash { get; } = Taking(25, Basket);

    internal static MethodInstanceModel Fill { get; } = Taking(26, Basket);

    internal static Bodies Callees { get; } = new(BodyOf(Make, static code => code.Return()),
        BodyOf(Register, static code => code.Argument(0).Set(1).Return()), BodyOf(Stash, static code => code.Argument(0).Set(1).Return()),
        BodyOf(Fill, static code => code.Argument(0).Int(1).Write(Stock).Return()), BodyOf(Keeper, static code => code.Argument(0).Set(1).Return()),
        BodyOf(Harmless, static code => code.Return()), BodyOf(Grower, static code => code.Argument(0).Set(1).Return()));

    internal static Lifetimes Outlived { get; } = new(Keeper);

    internal static LoopFieldMethodReader Methods { get; } = new(Graphs, Stacks, new HandlerInstructionFinder(), Uses,
        new PassedAddressResolver(Keepers(Callees), Outlived, new ArgumentTypeReader()), new EarliestReturnFinder(), new AddressedStructFinder(),
        CilOperation.LoadLocalAddress);

    internal static LoopFieldMethodReader ObjectMethods { get; } = new(Graphs, Stacks, new HandlerInstructionFinder(), Uses,
        new PassedAddressResolver(Keepers(Callees), Outlived, new ArgumentTypeReader()), new EarliestReturnFinder(), Objects, CilOperation.LoadLocal);

    internal static LoopObjectFinder Objects => new(new Calls(), Keepers(Callees), Graphs,
        new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()));

    internal static CalleeKeptAddressReader Keepers(ICalleeMethodBodyReader bodies, params MethodInstanceModel[] intrinsics) =>
        new(new SpreadingAnswerReader<PassedAddress>(new KeptArgumentReader(bodies, new Intrinsics(intrinsics), Uses, new ArgumentTypeReader())));

    // The method's facts, and its last loop.
    internal static (LoopFieldMethod Method, RoslynLoop Loop) Last(CilMethodBody body) => Last(Methods, body);

    internal static (LoopFieldMethod Method, RoslynLoop Loop) LastOfObjects(CilMethodBody body) => Last(ObjectMethods, body);

    private static (LoopFieldMethod Method, RoslynLoop Loop) Last(LoopFieldMethodReader reader, CilMethodBody body)
    {
        var layout = new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(body);
        var loops = new RoslynLoopFinder().Find(layout);
        return (reader.Read(body, layout, loops)!, loops[^1]);
    }

    internal static CilMethodBody Body(Func<CilBuilder, CilBuilder> write, params CilExceptionRegion[] regions)
    {
        var signature = MethodSignatureModel.Create(Int32, Int32);
        return new(new(new(Assembly, 0x06000001), new(Assembly, 0x02000004), "Run", true, signature, 1), 8,
            [CliValueKind.ValueType, CliValueKind.ValueType, CliValueKind.I4, CliValueKind.I4, CliValueKind.ValueType, CliValueKind.I8],
            write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [Builder, Builder, Int32, Int32, Union, Int64],
            ExceptionRegions = [.. regions],
        };
    }

    // The same with two objects, in the locals 6 and 7.
    internal static CilMethodBody ObjectBody(Func<CilBuilder, CilBuilder> write, params CilExceptionRegion[] regions)
    {
        var body = Body(write, regions);
        return body with
        {
            Locals = body.Locals.AddRange(CliValueKind.ManagedReference, CliValueKind.ManagedReference),
            LocalSignatureTypes = body.LocalSignatureTypes.AddRange(Basket, Basket),
        };
    }

    // A static method that takes the argument and returns nothing.
    internal static MethodInstanceModel Taking(int token, CliTypeIdentity argument)
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void), argument);
        return new(new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000004), $"M{token}", true, signature, 1), Owner, [], signature);
    }

    private static MethodInstanceModel Constructor(int token)
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void));
        return new(new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000006), ".ctor", false, signature, 1), Basket, [], signature);
    }

    // A static method that takes as many addresses and returns nothing; one without a body when external.
    internal static MethodInstanceModel Method(int token, int addresses = 1, bool external = false)
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void),
            [.. Enumerable.Repeat(Address, addresses)]);
        return new(new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000004), $"M{token}", true, signature, external ? 0 : 1), Owner,
            [], signature);
    }

    internal static CilMethodBody BodyOf(MethodInstanceModel method, Func<CilBuilder, CilBuilder> write) =>
        new(method.Definition, 8, [CliValueKind.I4, CliValueKind.ManagedAddress], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [Int32, Address],
            MethodInstance = method,
        };

    internal static CilBuilder Of(this CilBuilder code, int local) => code.Local(CilOperation.LoadLocalAddress, local);

    internal static CilBuilder Argument(this CilBuilder code, int argument) => code.Local(CilOperation.LoadArgument, argument);

    internal static CilBuilder Get(this CilBuilder code, int local) => code.Local(CilOperation.LoadLocal, local);

    internal static CilBuilder Set(this CilBuilder code, int local) => code.Local(CilOperation.StoreLocal, local);

    internal static CilBuilder Int(this CilBuilder code, int value) => code.Op(CilOperation.LoadInt32, value);

    internal static CilBuilder Inner(this CilBuilder code, CilOperand field) => code.Op(CilOperation.LoadFieldAddress, field);

    internal static CilBuilder Read(this CilBuilder code, CilOperand field) => code.Op(CilOperation.LoadField, field);

    internal static CilBuilder Write(this CilBuilder code, CilOperand field) => code.Op(CilOperation.StoreField, field);

    internal static CilBuilder New(this CilBuilder code, MethodInstanceModel constructor) =>
        code.Op(CilOperation.NewObject, new CilOperand.MethodInstance(constructor));

    internal static CilBuilder Drop(this CilBuilder code) => code.Op(CilOperation.Pop);

    internal static CilBuilder Call(this CilBuilder code, MethodInstanceModel method) =>
        code.Op(CilOperation.Call, new CilOperand.MethodInstance(method));

    // if (argument == 0) then;
    internal static CilBuilder Maybe(this CilBuilder code, Func<CilBuilder, CilBuilder> then)
    {
        var label = $"arm{Interlocked.Increment(ref _arms)}";
        return then(code.Argument(0).Branch(CilOperation.BranchIfTrue, label)).Label(label);
    }

    internal static FieldPath Path(params CilOperand[] fields) => new([.. fields]);

    internal static string Render(FieldPath path) => path.Fields.IsEmpty ? "all" : string.Join(".", path.Fields.Select(Name));

    internal static string Render(CilMethodBody body) => string.Join(" ", body.Instructions.Select(static instruction => instruction.Operand switch
    {
        CilOperand.Index { Value: var index } => $"{instruction.Operation}:{index}",
        CilOperand.Entity field => $"{instruction.Operation}:{Name(field)}",
        CilOperand.BranchTarget { Offset: var target } => $"{instruction.Operation}>{target}",
        _ => $"{instruction.Operation}",
    }));

    private static string Name(CilOperand field) => Declared[((CilOperand.Entity)field).Key].Name;

    private static CilOperand.Entity Field(int token, int owner, string name, CliTypeIdentity type, int? offset = null)
    {
        var key = new EntityKey(Assembly, 0x04000000 + token);
        Declared.Add(key, new(key, new(Assembly, 0x02000000 + owner), name, type.StackKind, false) { SignatureType = type, ExplicitOffset = offset });
        return new CilOperand.Entity(key);
    }

    internal sealed class Facts : ITypeRepository, IFieldRepository, IMethodRepository, ITypeDefinitionResolver
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "Fixture", $"T{key.MetadataToken}", key.MetadataToken != 0x02000004,
            [.. Declared.Values.Where(field => key.MetadataToken == 0x02000005 && field.DeclaringType == key).Select(static field => field.Key)], []);

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => GetTypeDefinition(new(Assembly,
            0x02000000 + (identity == Builder ? 1 : identity == SegmentType ? 2 : identity == Union ? 3 : identity == View ? 5 : identity == Basket ? 6 : 4)));

        public FieldDefinitionModel GetField(EntityKey key) => Declared[key];

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new KeyNotFoundException(key.ToString());
    }

    internal sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;
    }

    // Takes every access to stay within what it is given the address of.
    internal sealed class Parts : IPartAccessDecider
    {
        public bool StaysWithin(CilInstruction instruction, int operand, CliTypeIdentity part) => true;
    }

    // Counts what is read, to show an answer is found once.
    internal sealed class Bodies(params CilMethodBody[] bodies) : ICalleeMethodBodyReader
    {
        internal int Reads { get; private set; }

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            Reads++;
            body = bodies.FirstOrDefault(candidate => candidate.Method.Key == method.Key);
            return body is not null;
        }

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            TryReadMethodBody(method.Definition, out body);
    }

    internal sealed class Lifetimes(params MethodInstanceModel[] outlived) : ICallAddressLifetimeReader
    {
        public bool Outlives(MethodInstanceModel callee) => outlived.Contains(callee);
    }

    internal sealed class Intrinsics(params MethodInstanceModel[] methods) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = RuntimeIntrinsic.StringLength;
            return methods.Any(known => known.Definition.Key == method);
        }
    }
}
