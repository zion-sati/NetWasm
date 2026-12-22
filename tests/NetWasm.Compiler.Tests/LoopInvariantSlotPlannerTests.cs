// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The planner over in-memory bodies (offset = index): which loops of the for-loop shape access, unproven, a local or
// argument they never store, and what a test of it ahead of the loop needs to know.
public sealed class LoopInvariantSlotPlannerTests
{
    private const CliValueKind Reference = CliValueKind.ManagedReference;
    private const CliValueKind Integer = CliValueKind.I4;
    private const CliValueKind Address = CliValueKind.ManagedAddress;

    private static readonly AssemblyIdentity Assembly = new("LoopInvariantSlotUnitTests");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", Integer);
    private static readonly CliTypeIdentity Ints = CliTypeIdentity.SzArray(Int32);
    private static readonly CliTypeIdentity Box = CliTypeIdentity.Named(Assembly, "Test", "Box", isValueType: false);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Test", "Pair", isValueType: true);
    private static readonly CliTypeIdentity RefInt = CliTypeIdentity.ManagedByReference(Int32);
    private static readonly CilOperand Field = new CilOperand.Entity(new EntityKey(Assembly, 0x04000001));
    private static readonly CilOperand Element = new CilOperand.TypeIdentity(Int32);
    private static readonly MethodInstanceModel Get = Returning(0x06000002, "Get", Box, isStatic: false, Int32, Int32);
    private static readonly MethodInstanceModel Make = Returning(0x06000003, "Make", Box, isStatic: true, Box, Ints);

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var origins = new StackValueOriginAnalysis();
        var accesses = new ObjectReferenceAccesses(new Calls(), new NoIntrinsics());
        Assert.Throws<ArgumentNullException>(() => LoopInvariantSlotPlannerFactory.Create(null!, origins, accesses, new SlotDeclaredTypeReader(new ArgumentTypeReader()), null, null, null, 1));
        Assert.Throws<ArgumentNullException>(() => LoopInvariantSlotPlannerFactory.Create(dominance, null!, accesses, new SlotDeclaredTypeReader(new ArgumentTypeReader()), null, null, null, 1));
        Assert.Throws<ArgumentNullException>(() => LoopInvariantSlotPlannerFactory.Create(dominance, origins, null!, new SlotDeclaredTypeReader(new ArgumentTypeReader()), null, null, null, 1));
        Assert.Throws<ArgumentNullException>(() => LoopInvariantSlotPlannerFactory.Create(dominance, origins, accesses, null!, null, null, null, 1));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => Planner(budget: -1).Plan(Flow(Code.Sum())));
    }

    // for (i = 0; i < n; i++) sum += a[i]: a is read on every iteration and never stored.
    [Fact]
    public void PlansALoopOverAnArgumentItNeverStores()
    {
        var loop = Assert.Single(Plan(Code.Sum()));

        Assert.Equal((Code.Head, Code.Condition, Code.Back), (loop.Head, loop.Condition, loop.Back));
        Assert.Empty(loop.Entries);
        Assert.False(loop.Nested);
        Assert.Equal([new InvariantSlot(true, 0, null, false)], loop.Slots);
    }

    // Neither proof can say anything without its planner: no planner, no loops; each planner alone, its own accesses.
    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, false, true)]
    [InlineData(true, true, true, true)]
    public void PlansOnlyTheAccessesItsProofsCanTake(bool objects, bool addresses, bool objectSlot, bool addressSlot)
    {
        // A loop reading a[i] and storing through r.
        var flow = Flow(Code.Sum(body: Store(2)), Method(0x06000001, "Run", Box, isStatic: true, Ints, Int32, RefInt));

        var slots = Planner(objects, addresses).Plan(flow).SelectMany(static loop => loop.Slots).ToList();

        Assert.Equal(objectSlot, slots.Contains(new InvariantSlot(true, 0, null, false)));
        Assert.Equal(addressSlot, slots.Contains(new InvariantSlot(true, 2, Int32, false)));
    }

    // What the proofs already prove needs no test, an object access and an address access alike.
    [Fact]
    public void LeavesAccessesTheProofsProve()
    {
        var flow = Flow(Code.Sum(body: Store(2)), Method(0x06000001, "Run", Box, isStatic: true, Ints, Int32, RefInt));
        var read = Code.Head + 2;
        var write = Code.Head + 8;

        Assert.Empty(Planner(proves: new Proves(read, write)).Plan(flow));
        Assert.Single(Planner(proves: new Proves(read)).Plan(flow));
    }

    // A slot the loop stores, whose address the method takes, or that a known-argument copy fixes to null, has no test
    // to pass; a stored slot that holds no access needs none.
    [Theory]
    [InlineData("stored in the loop")]
    [InlineData("address taken")]
    [InlineData("known null")]
    public void LeavesSlotsATestCannotCover(string why)
    {
        var code = why switch
        {
            "stored in the loop" => Code.Sum(body: [Arg(0), (CilOperation.StoreArgument, Index(0))]),
            "address taken" => Code.Sum(prologue: [(CilOperation.LoadArgumentAddress, Index(0)), Pop()]),
            _ => Code.Sum(),
        };
        var method = Method(0x06000001, "Run", Box, isStatic: true, Ints, Int32);
        if (why == "known null") method = method with { KnownArguments = KnownArgumentSet.Of([new(0, KnownNull.Instance)]) };

        Assert.Empty(Plan(code, method));
    }

    // A known-argument copy that fixes another argument leaves the tested one alone.
    [Fact]
    public void AKnownArgumentElsewhereKeepsTheSlot()
    {
        var method = Method(0x06000001, "Run", Box, isStatic: true, Ints, Int32) with
        {
            KnownArguments = KnownArgumentSet.Of([new(1, new KnownExactObject(Box))]),
        };

        Assert.Single(Plan(Code.Sum(), method));
    }

    // A class's this is proven for the method as a whole by its callers, so it is no slot; a struct's this is the
    // address of its value, of the declaring type.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThisIsASlotOnlyAsAStructsAddress(bool valueType)
    {
        var owner = valueType ? Pair : Box;
        var method = Method(0x06000001, "Run", owner, isStatic: false, Int32);
        // sum += this.field, through the address or the reference.
        var code = Code.Sum(read: [Arg(0), (CilOperation.LoadField, Field)]);

        var plan = Plan(code, method);

        if (!valueType) Assert.Empty(plan);
        else Assert.Equal([new InvariantSlot(true, 0, Pair, false)], Assert.Single(plan).Slots);
    }

    // An address's element type comes from the slot's declared type, under its modifiers; a slot whose type is unknown,
    // open or a pointer, or a this that is no closed struct, is left out.
    [Theory]
    [InlineData("parameter", true)]
    [InlineData("modified parameter", true)]
    [InlineData("local", true)]
    [InlineData("local without types", false)]
    [InlineData("open element", false)]
    [InlineData("pointer element", false)]
    [InlineData("function pointer element", false)]
    [InlineData("not an address", false)]
    [InlineData("no method instance", true)]
    [InlineData("missing parameter", false)]
    [InlineData("open struct this", false)]
    [InlineData("class this", false)]
    public void TakesAnAddressElementFromTheDeclaredType(string slot, bool planned)
    {
        var modifier = CliTypeIdentity.Named(Assembly, "System.Runtime.InteropServices", "InAttribute", isValueType: false);
        var parameter = slot switch
        {
            "modified parameter" => CliTypeIdentity.Modified(RefInt, modifier, isRequired: true),
            "open element" => CliTypeIdentity.ManagedByReference(CliTypeIdentity.GenericParameter(method: true, 0)),
            "pointer element" => CliTypeIdentity.ManagedByReference(CliTypeIdentity.UnmanagedPointer(Int32)),
            "function pointer element" => CliTypeIdentity.ManagedByReference(CliTypeIdentity.FunctionPointer(
                new CliFunctionPointerSignature(0, 0, 0, new MethodSignatureModel(Int32, [])))),
            "not an address" => Int32,
            _ => RefInt,
        };
        var thisSlot = slot is "open struct this" or "class this";
        var local = slot.StartsWith("local", StringComparison.Ordinal);
        var declaring = slot == "open struct this"
            ? CliTypeIdentity.GenericInstantiation(Pair, [CliTypeIdentity.GenericParameter(method: false, 0)])
            : Box;
        CliTypeIdentity[] parameters = slot == "missing parameter" ? [] : thisSlot ? [Int32] : [parameter, Int32];
        var method = Method(0x06000001, "Run", declaring, isStatic: !thisSlot, parameters);
        // r = 1 on every iteration, through the slot.
        var code = Code.Sum(read: [Int(0)], body: Store(local ? 2 : 0, local),
            prologue: local ? [Arg(0), (CilOperation.StoreLocal, Index(2))] : []);
        var kinds = new Dictionary<(bool, int), CliValueKind> { [(true, 0)] = Address, [(false, 2)] = Address };

        var plan = Plan(code, method, localTypes: slot == "local without types" ? [] : local ? [Int32, Int32, RefInt] : default,
            kinds: kinds, withoutInstance: slot == "no method instance");

        var slots = plan.SelectMany(static loop => loop.Slots).ToList();
        Assert.Equal(planned, slots.Count == 1);
        if (planned) Assert.Equal(Int32, slots[0].Element);
    }

    // unaligned. reads raw memory without a check, so it is no access a test spares.
    [Fact]
    public void AnUnalignedAccessIsNoAccess()
    {
        var method = Method(0x06000001, "Run", Box, isStatic: true, RefInt, Int32);
        var code = Code.Sum(read: [Int(0)],
            body: [Arg(0), Int(1), (CilOperation.Unaligned, new CilOperand.ConstantI4(1)), (CilOperation.StoreObject, Element)]);

        Assert.Empty(Plan(code, method));
        Assert.Single(Plan(Code.Sum(read: [Int(0)], body: Store(0)), method));
    }

    // The value an access takes is followed back through dup to its load; a value of another origin, or of none known,
    // is no slot's, nor is one loaded in another block, which the proofs, following a value only within its block, could
    // not prove the access of.
    [Theory]
    [InlineData("dup", true)]
    [InlineData("across a branch", false)]
    [InlineData("virtual call", true)]
    [InlineData("call", false)]
    [InlineData("join", false)]
    [InlineData("direct call", false)]
    public void FollowsTheValueBackToItsSlot(string shape, bool planned)
    {
        (CilOperation, CilOperand)[] read = shape switch
        {
            // a.Length through a copy of a, then 0
            "dup" => [Arg(0), (CilOperation.Duplicate, None), (CilOperation.LoadArrayLength, None), (CilOperation.StoreLocal, Index(1)), Pop(), Int(0)],
            // Make(a).Get(): a's own access is the callee's
            "call" => [Arg(0), Call(Make), (CilOperation.LoadField, Field)],
            // box.Get(0), virtual or not: only callvirt checks its receiver itself
            "virtual call" => [Arg(2), Int(0), (CilOperation.CallVirtual, new CilOperand.MethodInstance(Get))],
            "direct call" => [Arg(2), Int(0), Call(Get)],
            // a held on the stack past a branch: (i != 0 ? a : a).Length with one load
            "across a branch" => [Arg(0), Local(0), (CilOperation.BranchIfTrue, Target(4)), (CilOperation.Nop, None),
                (CilOperation.LoadArrayLength, None)],
            // (i != 0 ? a : a).Length: two loads meet
            _ => [Local(0), (CilOperation.BranchIfTrue, Target(4)), Arg(0), (CilOperation.Branch, Target(5)), Arg(0),
                (CilOperation.LoadArrayLength, None)],
        };
        var method = Method(0x06000001, "Run", Box, isStatic: true, Ints, Int32, Box);

        Assert.Equal(planned, !Plan(Code.Sum(read: read), method).IsEmpty);
    }

    // A local stored past the loop where the loop's condition dominates the store: a copy run alone in the function would
    // reach it, so the test is not to pass to the twin. A store ahead of the loop, or past it where the condition does
    // not dominate, or never reached, is not.
    [Theory]
    [InlineData("after", true)]
    [InlineData("before", false)]
    [InlineData("unreached", false)]
    [InlineData("none", false)]
    public void MarksAnObjectSlotStoredWhereTheConditionDominates(string where, bool storedPast)
    {
        // a2 = a; loop over a2; then maybe a2 = null
        (CilOperation, CilOperand)[] after = where switch
        {
            "after" => [(CilOperation.LoadNull, None), (CilOperation.StoreLocal, Index(2))],
            "unreached" => [(CilOperation.Return, None), (CilOperation.LoadNull, None), (CilOperation.StoreLocal, Index(2))],
            _ => [],
        };
        (CilOperation, CilOperand)[] prologue = where == "none" ? [] : [Arg(0), (CilOperation.StoreLocal, Index(2))];
        var code = Code.Sum(read: [Local(2), Local(0), (CilOperation.LoadArrayElement, Element)], prologue: prologue, epilogue: after);
        var omitted = where == "unreached" ? new HashSet<int> { code.Length - 3, code.Length - 2, code.Length - 1 } : null;

        var loop = Assert.Single(Plan(code, Method(0x06000001, "Run", Box, isStatic: true, Ints, Int32), omitted: omitted));

        Assert.Equal([new InvariantSlot(false, 2, null, storedPast)], loop.Slots);
    }

    // An outer loop holding an inner one is Nested; the inner one is not, and a forward branch inside is no loop.
    [Fact]
    public void ALoopHoldingALoopIsNested()
    {
        (CilOperation, CilOperand)[] code =
        [
            Int(0), (CilOperation.StoreLocal, Index(0)), (CilOperation.Branch, Target(23)),
            // outer head: j = 0, then the inner loop
            Int(0), (CilOperation.StoreLocal, Index(3)), (CilOperation.Branch, Target(16)),
            // inner head: sum += a[j]; j++
            Arg(0), Local(3), (CilOperation.LoadArrayElement, Element), Local(1), (CilOperation.Add, None), (CilOperation.StoreLocal, Index(1)),
            Local(3), Int(1), (CilOperation.Add, None), (CilOperation.StoreLocal, Index(3)),
            Local(3), Arg(1), (CilOperation.BranchIfLessThanSigned, Target(6)),
            // i++
            Local(0), Int(1), (CilOperation.Add, None), (CilOperation.StoreLocal, Index(0)),
            Local(0), Arg(1), (CilOperation.BranchIfLessThanSigned, Target(3)),
            Ret(),
        ];

        var loops = Plan(code, locals: 4);

        Assert.Equal([(6, 18, false), (3, 25, true)], loops.Select(static loop => (loop.Head, loop.Back, loop.Nested)));
    }

    // Another branch into the condition from outside is an entry; a branch from outside to anywhere else in the loop
    // rules the loop out.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TakesOtherEntriesOnlyIntoTheCondition(bool toCondition)
    {
        // if (n != 0) goto condition (or the head); then the for loop as usual.
        var prologueLength = 2;
        var target = toCondition ? Code.Condition + prologueLength : Code.Head + prologueLength;
        var code = Code.Sum(prologue: [Arg(1), (CilOperation.BranchIfTrue, Target(target))]);

        var plan = Plan(code, Method(0x06000001, "Run", Box, isStatic: true, Ints, Int32));

        if (toCondition) Assert.Equal([1], Assert.Single(plan).Entries);
        else Assert.Empty(plan);
    }

    // The copy's size, nops aside, is the loop's; one past the budget is no loop.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void KeepsCopiesWithinTheBudget(int over, bool planned)
    {
        var code = Code.Sum(body: [(CilOperation.Nop, None)]);
        var cost = Code.Back - Code.Head + 1;

        Assert.Equal(planned, !Planner(budget: cost - over).Plan(Flow(code)).IsEmpty);
    }

    // Branches of other shapes are no loops: forward, to the first instruction, a head without the jump, a jump to the
    // head itself or past the loop, and a body with no jump at all.
    [Theory]
    [InlineData("no jump")]
    [InlineData("back to the start")]
    [InlineData("head without the jump")]
    [InlineData("jump to the head")]
    [InlineData("jump past the loop")]
    public void OtherShapesAreNoLoops(string shape)
    {
        (CilOperation, CilOperand)[] code = shape switch
        {
            // do { sum += a[i]; i++; } while (i < n)
            "no jump" => [Arg(0), Int(0), (CilOperation.LoadArrayElement, Element), Pop(), Arg(1), (CilOperation.BranchIfTrue, Target(0)), Ret()],
            "back to the start" => [Arg(0), Int(0), (CilOperation.LoadArrayElement, Element), Pop(), (CilOperation.Branch, Target(5)),
                Arg(1), (CilOperation.BranchIfTrue, Target(0)), Ret()],
            "head without the jump" => [Int(0), (CilOperation.StoreLocal, Index(0)), (CilOperation.Branch, Target(3)), Arg(0), Int(0),
                (CilOperation.LoadArrayElement, Element), Pop(), Arg(1), (CilOperation.BranchIfTrue, Target(4)), Ret()],
            "jump to the head" => [(CilOperation.Branch, Target(1)), Arg(0), Int(0), (CilOperation.LoadArrayElement, Element), Pop(),
                Arg(1), (CilOperation.BranchIfTrue, Target(1)), Ret()],
            _ => [(CilOperation.Branch, Target(7)), Arg(0), Int(0), (CilOperation.LoadArrayElement, Element), Pop(),
                Arg(1), (CilOperation.BranchIfTrue, Target(1)), Ret()],
        };

        Assert.Empty(Plan(code));
    }

    // A loop with no unproven access, or no loop at all, plans nothing.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlansNothingWithoutAnAccessInALoop(bool loop)
    {
        (CilOperation, CilOperand)[] code = loop
            ? Code.Sum(read: [Local(0)])
            : [Arg(0), Int(0), (CilOperation.LoadArrayElement, Element), Pop(), (CilOperation.Branch, Target(5)), Ret()];

        Assert.Empty(Plan(code));
    }

    // An access outside every loop, of a slot one loop stores, leaves that loop out and the other in.
    [Fact]
    public void PlansEachLoopForItsOwnSlots()
    {
        var first = Code.Sum(read: [Arg(0), (CilOperation.LoadArrayLength, None)], body: [Arg(0), (CilOperation.StoreArgument, Index(0))]);
        var second = Code.Sum(read: [Arg(0), (CilOperation.LoadArrayLength, None)]);
        (CilOperation, CilOperand)[] code = [.. first[..^1], .. second.Select(Shift(first.Length - 1))];

        var loop = Assert.Single(Plan(code));

        Assert.True(loop.Head > first.Length - 1);
    }

    private static Func<(CilOperation Operation, CilOperand Operand), (CilOperation, CilOperand)> Shift(int by) =>
        instruction => instruction.Operand is CilOperand.BranchTarget { Offset: var target }
            ? (instruction.Operation, Target(target + by))
            : instruction;

    // The for loop: i = 0; br condition; head: sum += read; body; i++; condition: if (i < n) goto head; epilogue; ret.
    internal static class Code
    {
        public const int Head = 3;
        public const int Condition = Head + 10;
        public const int Back = Condition + 2;

        public static (CilOperation, CilOperand)[] Skip() => [(CilOperation.Branch, Target(1)), (CilOperation.Nop, None)];

        public static (CilOperation, CilOperand)[] Sum(
            (CilOperation, CilOperand)[]? read = null,
            (CilOperation, CilOperand)[]? body = null,
            (CilOperation, CilOperand)[]? prologue = null,
            (CilOperation, CilOperand)[]? epilogue = null,
            int counter = 0)
        {
            prologue ??= [];
            read ??= [Arg(0), Local(counter), (CilOperation.LoadArrayElement, Element)];
            body ??= [];
            epilogue ??= [];
            var head = prologue.Length + 3;
            var list = new List<(CilOperation, CilOperand)>();
            list.AddRange(prologue);
            list.AddRange([Int(0), (CilOperation.StoreLocal, Index(counter))]);
            var jump = list.Count;
            list.Add((CilOperation.Branch, Target(0)));
            list.AddRange(read.Select(Shift(head)));
            list.AddRange([Local(1), (CilOperation.Add, None), (CilOperation.StoreLocal, Index(1))]);
            list.AddRange(body.Select(Shift(list.Count)));
            list.AddRange([Local(counter), Int(1), (CilOperation.Add, None), (CilOperation.StoreLocal, Index(counter))]);
            var condition = list.Count;
            list[jump] = (CilOperation.Branch, Target(condition));
            list.AddRange([Local(counter), Arg(1), (CilOperation.BranchIfLessThanSigned, Target(head))]);
            list.AddRange(epilogue);
            list.Add(Ret());
            return [.. list];
        }
    }

    internal static (CilOperation, CilOperand) Arg(int index) => (CilOperation.LoadArgument, Index(index));

    // *slot = 1, through an address argument or local.
    internal static (CilOperation, CilOperand)[] Store(int slot, bool local = false) =>
        [local ? Local(slot) : Arg(slot), Int(1), (CilOperation.StoreObject, Element)];

    internal static (CilOperation, CilOperand) Local(int index) => (CilOperation.LoadLocal, Index(index));

    internal static (CilOperation, CilOperand) Int(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    internal static (CilOperation, CilOperand) Call(MethodInstanceModel method) => (CilOperation.Call, new CilOperand.MethodInstance(method));

    internal static (CilOperation, CilOperand) Pop() => (CilOperation.Pop, None);

    internal static (CilOperation, CilOperand) Ret() => (CilOperation.Return, None);

    internal static CilOperand None { get; } = new CilOperand.None();

    internal static CilOperand.Index Index(int index) => new(index);

    private static CilOperand.BranchTarget Target(int offset) => new(offset);

    internal static MethodInstanceModel Method(int token, string name, CliTypeIdentity declaring, bool isStatic, params CliTypeIdentity[] parameters) =>
        Returning(token, name, declaring, isStatic, CliTypeIdentity.FromStackKind(CliValueKind.Void), parameters);

    private static MethodInstanceModel Returning(
        int token, string name, CliTypeIdentity declaring, bool isStatic, CliTypeIdentity returns, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(returns, [.. parameters]);
        return new(new MethodDefinitionModel(new EntityKey(Assembly, token), new EntityKey(Assembly, 0x02000001), name, isStatic, signature, 1),
            declaring, [], signature);
    }

    private static ImmutableArray<InvariantSlotLoop> Plan(
        (CilOperation Operation, CilOperand Operand)[] code,
        MethodInstanceModel? method = null,
        ImmutableArray<CliTypeIdentity> localTypes = default,
        Dictionary<(bool, int), CliValueKind>? kinds = null,
        bool withoutInstance = false,
        HashSet<int>? omitted = null,
        int locals = 3) =>
        Planner().Plan(Flow(code, method, localTypes, kinds, withoutInstance, omitted, locals));

    // Integer locals (the counter, the sum and the rest) but for local 2, a reference, unless kinds says otherwise;
    // arguments take their declared types' kinds, and this a reference or an address.
    internal static ValidatedControlFlowGraph Flow(
        (CilOperation Operation, CilOperand Operand)[] code,
        MethodInstanceModel? method = null,
        ImmutableArray<CliTypeIdentity> localTypes = default,
        Dictionary<(bool, int), CliValueKind>? kinds = null,
        bool withoutInstance = false,
        HashSet<int>? omitted = null,
        int locals = 3,
        ImmutableHashSet<int>? nonNull = null)
    {
        method ??= Method(0x06000001, "Run", Box, isStatic: true, Ints, Int32);
        kinds ??= [];
        var arguments = (method.Definition.IsStatic ? [] : new[] { method.DeclaringType.IsValueType ? Address : Reference })
            .Concat(method.Signature.ParameterTypes).ToList();
        // An argument past the signature's, as a test of a mismatched instance has, is an integer.
        while (arguments.Count < 2) arguments.Add(Integer);
        for (var index = 0; index < arguments.Count; index++)
        {
            if (kinds.TryGetValue((true, index), out var kind)) arguments[index] = kind;
        }
        var localKinds = Enumerable.Range(0, locals)
            .Select(index => kinds.TryGetValue((false, index), out var kind) ? kind : index == 2 ? Reference : Integer).ToArray();
        var body = new CilMethodBody(method.Definition, 8, [.. localKinds],
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))])
        {
            MethodInstance = withoutInstance ? null : method,
            NonNullArguments = nonNull ?? [],
            LocalSignatureTypes = localTypes.IsDefault ? [.. localKinds.Select(CliTypeIdentity.FromStackKind)] : localTypes,
        };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var stacks = Stacks(code, arguments, localKinds);
        return new ValidatedControlFlowGraph(graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, block => stacks[block.StartOffset]),
            stacks.Select((stack, offset) => (stack, offset)).Where(entry => omitted?.Contains(entry.offset) != true)
                .ToImmutableDictionary(entry => entry.offset, entry => entry.stack));
    }

    // Each instruction's entry stack, followed in order: a branch records its target's, and an instruction that ends a
    // run starts the next from its recorded one or empty.
    private static ImmutableArray<CliValueKind>[] Stacks(
        (CilOperation Operation, CilOperand Operand)[] code, List<CliValueKind> arguments, CliValueKind[] locals)
    {
        var stacks = new ImmutableArray<CliValueKind>[code.Length];
        var recorded = new Dictionary<int, List<CliValueKind>>();
        var stack = new List<CliValueKind>();
        var ended = false;
        for (var offset = 0; offset < code.Length; offset++)
        {
            if (ended) stack = recorded.TryGetValue(offset, out var target) ? [.. target] : [];
            ended = false;
            stacks[offset] = [.. stack];
            var (operation, operand) = code[offset];
            switch (operation)
            {
                case CilOperation.LoadArgument:
                    stack.Add(arguments[((CilOperand.Index)operand).Value]);
                    break;
                case CilOperation.LoadLocal:
                    stack.Add(locals[((CilOperand.Index)operand).Value]);
                    break;
                case CilOperation.LoadNull:
                    stack.Add(Reference);
                    break;
                case CilOperation.LoadInt32:
                    stack.Add(Integer);
                    break;
                case CilOperation.LoadArgumentAddress or CilOperation.LoadLocalAddress:
                    stack.Add(Address);
                    break;
                case CilOperation.StoreArgument or CilOperation.StoreLocal or CilOperation.Pop:
                    stack.RemoveAt(stack.Count - 1);
                    break;
                case CilOperation.Duplicate:
                    stack.Add(stack[^1]);
                    break;
                case CilOperation.Add:
                    stack.RemoveAt(stack.Count - 1);
                    stack[^1] = Integer;
                    break;
                case CilOperation.LoadField or CilOperation.LoadArrayLength or CilOperation.LoadObject:
                    stack[^1] = Integer;
                    break;
                case CilOperation.StoreObject or CilOperation.StoreField:
                    stack.RemoveRange(stack.Count - 2, 2);
                    break;
                case CilOperation.LoadArrayElement:
                    stack.RemoveAt(stack.Count - 1);
                    stack[^1] = Integer;
                    break;
                case CilOperation.Call or CilOperation.CallVirtual when operand is CilOperand.MethodInstance { Value: var method }:
                    var taken = method.Signature.ParameterTypes.Length + (method.Definition.IsStatic ? 0 : 1);
                    stack.RemoveRange(stack.Count - taken, taken);
                    if (method.Signature.ReturnType != CliValueKind.Void) stack.Add(method.Signature.ReturnType);
                    break;
                case CilOperation.BranchIfTrue or CilOperation.BranchIfFalse:
                    stack.RemoveAt(stack.Count - 1);
                    recorded[((CilOperand.BranchTarget)operand).Offset] = [.. stack];
                    break;
                case CilOperation.BranchIfLessThanSigned:
                    stack.RemoveRange(stack.Count - 2, 2);
                    recorded[((CilOperand.BranchTarget)operand).Offset] = [.. stack];
                    break;
                case CilOperation.Branch:
                    recorded[((CilOperand.BranchTarget)operand).Offset] = [.. stack];
                    ended = true;
                    break;
                case CilOperation.Return:
                    ended = true;
                    break;
            }
        }
        return stacks;
    }

    // A body the constant argument reducer reduced: no caller passes null for the array, so the reducer decided its test
    // and recorded it. The object proof then proves the loop's reads of it from the start, and a second optimization
    // copies nothing; without the record it would copy the loop behind a new test, which the reducer would decide in turn.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReducedBodysArgumentNoCallerPassesNullIsNotCopiedAgain(bool recorded)
    {
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var planner = LoopInvariantSlotPlannerFactory.Create(dominance, new StackValueOriginAnalysis(),
            new ObjectReferenceAccesses(new Calls(), new NoIntrinsics()), new SlotDeclaredTypeReader(new ArgumentTypeReader()),
            ObjectNullCheckEliminatorFactory.Planner(dominance, new Calls(), new NoIntrinsics()), null, null, 256);

        var plan = planner.Plan(Flow(Code.Sum(), nonNull: recorded ? [0] : []));

        if (recorded) Assert.Empty(plan);
        else Assert.Equal(new InvariantSlot(true, 0, null, false), Assert.Single(Assert.Single(plan).Slots));
    }

    private static ILoopInvariantSlotPlanner Planner(
        bool objects = true, bool addresses = true, Proves? proves = null, int budget = 256, ILoopElementRangePlanner? ranges = null)
    {
        proves ??= new Proves();
        return LoopInvariantSlotPlannerFactory.Create(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new StackValueOriginAnalysis(),
            new ObjectReferenceAccesses(new Calls(), new NoIntrinsics()), new SlotDeclaredTypeReader(new ArgumentTypeReader()), objects ? proves : null, addresses ? proves : null, ranges, budget);
    }

    // A loop's element ranges join its slots: their arrays are tested for null ahead of the range test, and a loop with
    // nothing else to test is planned for them alone.
    [Fact]
    public void PlansALoopForItsElementRangesAlone()
    {
        // Local 2 and argument 0, which the loop never stores (the range planner leaves arrays it stores out).
        var ranges = new Ranges(new LoopElementRanges([], 1, [(true, 0), (false, 2)], ImmutableDictionary<int, ImmutableArray<CilInstruction>>.Empty));

        var loop = Assert.Single(Planner(objects: false, addresses: false, ranges: ranges).Plan(Flow(Code.Sum())));

        Assert.Same(ranges.Planned, loop.Ranges);
        Assert.Equal([new InvariantSlot(false, 2, null, false), new InvariantSlot(true, 0, null, false)], loop.Slots);
        Assert.Equal([new CountedLoopSpan(Code.Head, Code.Condition, Code.Back, true)], ranges.Seen);
    }

    // An array whose address the method takes is no slot a test can cover, so the loop's ranges go untested.
    [Fact]
    public void LeavesRangesWhoseArrayATestCannotCover()
    {
        var ranges = new Ranges(new LoopElementRanges([], 1, [(true, 0)], ImmutableDictionary<int, ImmutableArray<CilInstruction>>.Empty));
        var code = Code.Sum(prologue: [(CilOperation.LoadArgumentAddress, Index(0)), Pop()]);

        Assert.Empty(Planner(objects: false, addresses: false, ranges: ranges).Plan(Flow(code)));
        // Nor does the object proof's test of it: the array is no slot for either.
        Assert.Empty(Planner(ranges: ranges).Plan(Flow(code)));
    }

    // A loop the range planner plans nothing for is left to the proofs.
    [Fact]
    public void ALoopWithoutRangesNeedsAnAccessToTest()
    {
        var ranges = new Ranges(null);

        Assert.Empty(Planner(objects: false, addresses: false, ranges: ranges).Plan(Flow(Code.Sum())));
        Assert.Null(Assert.Single(Planner(ranges: ranges).Plan(Flow(Code.Sum()))).Ranges);
    }

    // Plans the given ranges for the first loop it is shown, recording the loops.
    private sealed class Ranges(LoopElementRanges? planned) : ILoopElementRangePlanner
    {
        public LoopElementRanges? Planned => planned;

        public List<CountedLoopSpan> Seen { get; } = [];

        public IReadOnlyDictionary<int, LoopElementRanges> Plan(ValidatedControlFlowGraph controlFlow, IReadOnlyList<CountedLoopSpan> loops)
        {
            Seen.AddRange(loops);
            return planned is null ? new Dictionary<int, LoopElementRanges>() : new Dictionary<int, LoopElementRanges> { [loops[0].Head] = planned };
        }
    }

    // Proves the offsets given, of object or address accesses alike.
    private sealed class Proves(params int[] offsets) : IObjectNullCheckPlanner, IByRefNullCheckPlanner
    {
        public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow) => [.. offsets];
    }

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operation is CilOperation.Call or CilOperation.CallVirtual ? (instruction.Operand as CilOperand.MethodInstance)?.Value : null;
    }

    private sealed class NoIntrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }
}
