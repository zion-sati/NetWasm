// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.DeadValues;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.DeadValues;

// What stays of a body: a value nothing live reads goes with the instructions that computed it, a store no live load
// reads goes, and a live instruction whose value only removed ones read gets a pop. A call, a division that may throw,
// a static field read, a store to a local whose address is taken or that is pinned, a value meeting another at a join,
// control flow, a nop and code no path reaches stay. A value that only crosses branches goes when nothing live reads it. A field read or an array's length through a
// reference goes only where the body's null check proof finds the reference non-null: after a test of it or an access
// that checked it, the slot unchanged since, and without a volatile prefix.
public sealed class LiveInstructionMarkerTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly EntityKey Owner = new(Assembly, 0x02000001);
    private static readonly EntityKey PlainType = new(Assembly, 0x02000003);
    private static readonly EntityKey PlainField = new(Assembly, 0x04000002);
    private static readonly EntityKey InstanceField = new(Assembly, 0x04000004);
    private static readonly CilOperand Instance = new CilOperand.Entity(InstanceField);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    private static readonly CliTypeIdentity Math = CliTypeIdentity.Named(CoreLib, "System", "Math", isValueType: false);
    private static readonly CliTypeIdentity Plain = CliTypeIdentity.Named(Assembly, "Fixture", "Plain", isValueType: false);
    private static readonly MethodDefinitionModel Exp = Method(0x10, "Exp", CliValueKind.F8, CliValueKind.F8);
    private static readonly MethodDefinitionModel Next = Method(0x11, "Next", CliValueKind.I4);
    private static readonly MethodDefinitionModel Twice = Method(0x12, "Twice", CliValueKind.I4, CliValueKind.I4);
    private static readonly MethodDefinitionModel Touch = Method(0x13, "Touch", CliValueKind.Void, CliValueKind.I4);
    // The callees the bodies below record as effect-free (EffectFreeCallProgramReducer).
    private static readonly ImmutableHashSet<string> EffectFree =
        [.. new[] { Next, Twice, Touch }.Select(static method => Call(method, Plain).Value.CanonicalName)];

    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void MarksWhatStays(string shape)
    {
        var (body, expected) = Cases[shape];
        var validated = Validator().Validate(Graphs().Build(body));

        var marked = Marker().Mark(validated, new StackValueOriginAnalysis().Analyze(validated));

        Assert.Equal(expected, Render(body, marked));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var body = Body(code => code.Zero());
        var validated = Validator().Validate(Graphs().Build(body));
        var origins = new StackValueOriginAnalysis().Analyze(validated);

        Assert.Throws<ArgumentNullException>(() => Marker().Mark(null!, origins));
        Assert.Throws<ArgumentNullException>(() => Marker().Mark(validated, null!));
        Assert.Throws<ArgumentNullException>(() => new LiveInstructionMarker(null!, new SlotAccessReader(), new CilSlotLivenessAnalyzer(new SlotAccessReader())));
        Assert.Throws<ArgumentNullException>(() => new LiveInstructionMarker(Classifiers(), null!, new CilSlotLivenessAnalyzer(new SlotAccessReader())));
        Assert.Throws<ArgumentNullException>(() => new LiveInstructionMarker(Classifiers(), new SlotAccessReader(), null!));
    }

    private static readonly Dictionary<string, (CilMethodBody Body, string Expected)> Cases = new()
    {
        ["nothing to remove"] = (Body(code => code.Local(CilOperation.LoadArgument, 0).Return()), "unchanged"),
        ["sum stored to a local nothing reads"] = (Body(code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 1)
            .Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0).Zero()), "LoadInt32 Return"),
        ["sum stored to a local read after"] = (Body(code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 1)
            .Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0).Local(CilOperation.LoadLocal, 0).Return()), "unchanged"),
        ["store overwritten before any read"] = (Body(code => code.Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 0)
            .Op(CilOperation.LoadInt32, 2).Local(CilOperation.StoreLocal, 0).Local(CilOperation.LoadLocal, 0).Return()),
            "LoadInt32 StoreLocal LoadLocal Return"),
        ["store a path reads, overwritten on the other"] = (Body(code => code.Local(CilOperation.LoadArgument, 0)
            .Local(CilOperation.StoreLocal, 0).Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfFalse, "read")
            .Op(CilOperation.LoadInt32, 3).Local(CilOperation.StoreLocal, 0).Label("read").Local(CilOperation.LoadLocal, 0).Return()),
            "unchanged"),
        ["chain of locals nothing reads"] = (Body(code => code.Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 0)
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1).Zero()), "LoadInt32 Return"),
        ["argument store nothing reads"] = (Body(code => code.Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreArgument, 0).Zero()),
            "LoadInt32 Return"),
        ["call whose result only a removed sum reads"] = (Body(code => code.Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.Call, Call(Next, Plain)).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0).Zero()),
            "Call Pop LoadInt32 Return"),
        ["pop of a call"] = (Body(code => code.Op(CilOperation.Call, Call(Next, Plain)).Op(CilOperation.Pop).Zero()), "unchanged"),
        ["pure Math call nothing reads"] = (Body(code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.ConvertFloat64)
            .Op(CilOperation.Call, Call(Exp, Math)).Op(CilOperation.Pop).Zero()), "LoadInt32 Return"),
        ["division that may throw"] = (Body(code => code.Op(CilOperation.LoadInt32, 10).Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.Divide).Local(CilOperation.StoreLocal, 0).Zero()),
            "LoadInt32 LoadArgument Divide Pop LoadInt32 Return"),
        ["division by a constant"] = (Body(code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 10)
            .Op(CilOperation.Divide).Local(CilOperation.StoreLocal, 0).Zero()), "LoadInt32 Return"),
        ["static field read"] = (Body(code => code.Op(CilOperation.LoadStaticField, new CilOperand.Entity(PlainField))
            .Local(CilOperation.StoreLocal, 0).Zero()), "LoadStaticField Pop LoadInt32 Return"),
        ["dup whose copies are both stored and one read"] = (Body(code => code.Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.Duplicate).Local(CilOperation.StoreLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Return()), "unchanged"),
        ["dup nothing reads"] = (Body(code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.Duplicate).Op(CilOperation.Add)
            .Local(CilOperation.StoreLocal, 0).Zero()), "LoadInt32 Return"),
        ["store to a local whose address is taken"] = (Body(code => code.Local(CilOperation.LoadArgument, 0)
            .Local(CilOperation.StoreLocal, 0).Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop).Zero()), "unchanged"),
        ["store to a pinned local"] = (Body(code => code.Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 0).Zero(),
            pinned: [0]), "unchanged"),
        ["store to an unpinned local beside a pinned one"] = (Body(code => code.Local(CilOperation.LoadArgument, 0)
            .Local(CilOperation.StoreLocal, 0).Zero(), pinned: [1]), "LoadInt32 Return"),
        ["value crossing a branch"] = (Body(code => code.Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfFalse, "store").Label("store").Local(CilOperation.StoreLocal, 0).Zero()),
            "LoadArgument BranchIfFalse LoadInt32 Return"),
        ["value crossing a branch, one path throwing"] = (Body(code => code.Op(CilOperation.LoadInt32, 1).Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "drop").Op(CilOperation.LoadNull).Op(CilOperation.Throw).Label("drop")
            .Op(CilOperation.Pop).Zero()), "LoadArgument BranchIfTrue LoadNull Throw LoadInt32 Return"),
        ["value crossing a branch, one path reading it"] = (Body(code => code.Op(CilOperation.LoadInt32, 1).Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "drop").Return().Label("drop").Op(CilOperation.Pop).Zero()), "unchanged"),
        ["call's value crossing a branch to a store nothing reads"] = (Body(code => code.Op(CilOperation.Call, Call(Next, Plain))
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfFalse, "store").Label("store")
            .Local(CilOperation.StoreLocal, 0).Zero()), "Call Pop LoadArgument BranchIfFalse LoadInt32 Return"),
        ["call's value one path returns and another converts and drops"] = (Body(code => code.Op(CilOperation.Call, Call(Next, Plain))
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "drop").Return().Label("drop")
            .Op(CilOperation.ConvertInt32).Op(CilOperation.Pop).Zero()), "unchanged"),
        ["call's value one path stores for nothing and another drops"] = (Body(code => code.Op(CilOperation.Call, Call(Next, Plain))
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "drop").Local(CilOperation.StoreLocal, 0).Zero()
            .Label("drop").Op(CilOperation.Pop).Zero()), "Call Pop LoadArgument BranchIfTrue LoadInt32 Return LoadInt32 Return"),
        ["call's value one path converts and drops and another brings to a join"] = (Body(code => code.Op(CilOperation.Call, Call(Next, Plain))
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "drop").Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "store").Op(CilOperation.Pop).Op(CilOperation.LoadInt32, 2).Label("store")
            .Local(CilOperation.StoreLocal, 0).Zero().Label("drop").Op(CilOperation.ConvertInt32).Op(CilOperation.Pop).Zero()), "unchanged"),
        ["call's value one exit of a loop returns and the other converts and drops"] = (Body(code => code.Op(CilOperation.Call, Call(Next, Plain))
            .Label("loop").Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "again").Return().Label("again")
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "loop").Op(CilOperation.ConvertInt32)
            .Op(CilOperation.Pop).Zero()), "unchanged"),
        ["call's value a loop converts, drops and replaces"] = (Body(code => code.Op(CilOperation.Call, Call(Next, Plain)).Label("loop")
            .Op(CilOperation.ConvertInt32).Op(CilOperation.Pop).Op(CilOperation.LoadInt32, 2).Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "loop").Return()), "unchanged"),
        ["value held across a loop"] = (Body(code => code.Op(CilOperation.LoadInt32, 1).Label("loop").Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "loop").Op(CilOperation.Pop).Zero()), "LoadArgument BranchIfTrue LoadInt32 Return"),
        ["values meeting at a join"] = (Body(code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 1)
            .Op(CilOperation.Add).Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfFalse, "store")
            .Op(CilOperation.LoadInt32, 2).Op(CilOperation.Add).Label("store").Local(CilOperation.StoreLocal, 0).Zero()), "unchanged"),
        ["code no path reaches"] = (Body(code => code.Zero().Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 0)
            .Zero()), "unchanged"),
        ["nop"] = (Body(code => code.Op(CilOperation.Nop).Zero()), "unchanged"),
        ["call to an effect-free method only a removed sum reads"] = (Body(code => code.Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.Call, Call(Next, Plain)).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0).Zero(),
            effectFree: EffectFree), "LoadInt32 Return"),
        ["pop of a call to an effect-free method"] = (Body(code => code.Op(CilOperation.Call, Call(Next, Plain)).Op(CilOperation.Pop)
            .Zero(), effectFree: EffectFree), "LoadInt32 Return"),
        ["call to an effect-free method whose result is returned"] = (Body(code => code.Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.Call, Call(Twice, Plain)).Return(), effectFree: EffectFree), "unchanged"),
        ["effect-free call whose argument may throw"] = (Body(code => code.Op(CilOperation.LoadInt32, 10)
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.Divide).Op(CilOperation.Call, Call(Twice, Plain))
            .Op(CilOperation.Pop).Zero(), effectFree: EffectFree), "LoadInt32 LoadArgument Divide Pop LoadInt32 Return"),
        ["effect-free void call whose argument may throw"] = (Body(code => code.Op(CilOperation.LoadInt32, 10)
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.Divide).Op(CilOperation.Call, Call(Touch, Plain)).Zero(),
            effectFree: EffectFree), "LoadInt32 LoadArgument Divide Pop LoadInt32 Return"),
        ["call to a method the body does not record"] = (Body(code => code.Op(CilOperation.Call, Call(Next, Plain))
            .Op(CilOperation.Pop).Zero(), effectFree: ["Other"]), "unchanged"),
        ["field read of an unchecked reference nothing reads"] = (ObjectBody(code => code.Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.LoadField, Instance).Local(CilOperation.StoreLocal, 1).Zero()),
            "LoadArgument LoadField Pop LoadInt32 Return"),
        ["field read after a null test nothing reads"] = (ObjectBody(code => code.Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfFalse, "end").Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadField, Instance)
            .Local(CilOperation.StoreLocal, 1).Label("end").Zero()), "LoadArgument BranchIfFalse LoadInt32 Return"),
        ["array length after a null test nothing reads"] = (ObjectBody(code => code.Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfFalse, "end").Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadArrayLength)
            .Op(CilOperation.ConvertInt32).Local(CilOperation.StoreLocal, 1).Label("end").Zero()),
            "LoadArgument BranchIfFalse LoadInt32 Return"),
        ["second field read of a reference the first checked"] = (ObjectBody(code => code.Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.LoadField, Instance).Op(CilOperation.Pop).Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.LoadField, Instance).Local(CilOperation.StoreLocal, 1).Zero()),
            "LoadArgument LoadField Pop LoadInt32 Return"),
        ["field read after the checked slot is reassigned"] = (ObjectBody(code => code.Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.LoadField, Instance).Op(CilOperation.Pop).Op(CilOperation.LoadNull).Local(CilOperation.StoreArgument, 0)
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadField, Instance).Local(CilOperation.StoreLocal, 1).Zero()),
            "LoadArgument LoadField Pop LoadNull StoreArgument LoadArgument LoadField Pop LoadInt32 Return"),
        ["volatile field read after a null test"] = (ObjectBody(code => code.Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfFalse, "end").Local(CilOperation.LoadArgument, 0).Op(CilOperation.Volatile)
            .Op(CilOperation.LoadField, Instance).Local(CilOperation.StoreLocal, 1).Label("end").Zero()),
            "LoadArgument BranchIfFalse LoadArgument Volatile LoadField Pop LoadInt32 Return"),
    };

    // The live instructions in order, each followed by Pop where one is added after it; "unchanged" when all stay.
    private static string Render(CilMethodBody body, LiveInstructions? marked) => marked is null
        ? "unchanged"
        : string.Join(" ", body.Instructions.Select((instruction, index) => !marked.Live[index]
            ? null
            : marked.PopAfter[index] ? $"{instruction.Operation} Pop" : instruction.Operation.ToString()).OfType<string>());

    private static LiveInstructionMarker Marker() => new(Classifiers(), new SlotAccessReader(), new CilSlotLivenessAnalyzer(new SlotAccessReader()));

    private static InstructionEffectClassifierFactory Classifiers() => new(Classifier(), new DirectCallReader(),
        ObjectNullCheckEliminatorFactory.Planner(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new Program(), new Program()));

    private static InstructionEffectClassifier Classifier() =>
        new(new Program(), new PureMathCallClassifier(), NoVersionMarks.Instance, new IntegerConstantReader());

    private static IControlFlowGraphBuilder Graphs() => new ControlFlowGraphBuilderFactory().Create();

    private static ITypedStackValidator Validator()
    {
        var program = new Program();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
    }

    private static CilOperand.MethodInstance Call(MethodDefinitionModel method, CliTypeIdentity owner) =>
        new CilOperand.MethodInstance(new(method, owner, [], method.Signature));

    // static int Run(int), with two int locals.
    private static CilMethodBody Body(Func<CilBuilder, CilBuilder> write, ImmutableHashSet<int>? pinned = null,
        ImmutableHashSet<string>? effectFree = null)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4, [CliValueKind.I4]);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), Owner, "Run", true, signature, 1);
        return new(method, 8, [CliValueKind.I4, CliValueKind.I4], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [Int32, Int32],
            PinnedLocals = pinned ?? [],
            EffectFreeCallees = effectFree ?? [],
        };
    }

    // static int Run(object), with an object local and an int local.
    private static CilMethodBody ObjectBody(Func<CilBuilder, CilBuilder> write)
    {
        var signature = new MethodSignatureModel(Int32, [Object]);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000002), Owner, "Run", true, signature, 1);
        return new(method, 8, [CliValueKind.ManagedReference, CliValueKind.I4], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [Object, Int32],
        };
    }

    private static MethodDefinitionModel Method(int token, string name, CliValueKind result, params CliValueKind[] parameters) =>
        new(new(Assembly, 0x06000000 + token), Owner, name, true, MethodSignatureModel.Create(result, parameters), 1);

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository, IRuntimeIntrinsicRegistry, ICalledMethodResolver
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "Fixture", "Plain", false, [PlainField], []);

        public FieldDefinitionModel GetField(EntityKey key) => new(key, PlainType, "Value", CliValueKind.I4, key != InstanceField);

        public MethodDefinitionModel GetMethod(EntityKey key) => new[] { Exp, Next, Twice, Touch }.Single(method => method.Key == key);

        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } ? method : null;

        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }
}
