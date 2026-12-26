// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.RuntimeAsync;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.RuntimeAsync;

// A lowered method's request that the override it calls take the call directly: every target of the call that is not
// lowered declines it as its first instruction, once; a call with a target that cannot decline (no body here, an
// intrinsic, an import) or that is not a call the reducer can read keeps a Normal call, its request a nop and its await
// the returned task's.
public sealed class VirtualDirectCallProgramReducerComposedTests
{
    private static readonly AssemblyIdentity Assembly = new("VirtualDirectFixture");
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Fixture", "Shapes", false);
    private static readonly CliTypeIdentity RuntimeType =
        CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "RuntimeAsync", false);
    private static readonly CliTypeIdentity Task = CliTypeIdentity.Named(Assembly, "System.Threading.Tasks", "Task", false);
    private static readonly CliTypeIdentity Frame =
        CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "RuntimeAsyncFrame", false);
    private static readonly CliTypeIdentity Void = CliTypeIdentity.Primitive("void", CliValueKind.Void);
    private static readonly CliTypeIdentity Boolean = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly CliTypeIdentity Integer = CliTypeIdentity.Primitive("int", CliValueKind.I4);

    private readonly Runtime _runtime = new();

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => VirtualDirectCallProgramReducerFactory.Create(null!, _runtime, new Delegates(), new Intrinsics(), UnrecordedProgramFacts.Instance));
        Assert.Throws<ArgumentNullException>(() => VirtualDirectCallProgramReducerFactory.Create(_runtime, null!, new Delegates(), new Intrinsics(), UnrecordedProgramFacts.Instance));
        Assert.Throws<ArgumentNullException>(() => VirtualDirectCallProgramReducerFactory.Create(_runtime, _runtime, null!, new Intrinsics(), UnrecordedProgramFacts.Instance));
        Assert.Throws<ArgumentNullException>(() => VirtualDirectCallProgramReducerFactory.Create(_runtime, _runtime, new Delegates(), null!, UnrecordedProgramFacts.Instance));
        Assert.Throws<ArgumentNullException>(() => VirtualDirectCallProgramReducerFactory.Create(_runtime, _runtime, new Delegates(), new Intrinsics(), null!));
        Assert.Throws<ArgumentNullException>(() => Reducer().Reduce(null!, ReachabilityRoots.Empty));
    }

    // Each target that is not lowered declines the request once, however many calls reach it; one that declines already,
    // and a lowered one, are left as they are.
    [Fact]
    public void EachOrdinaryTargetDeclinesOnce()
    {
        var lowered = Method(10, "Lowered", runtimeAsync: true);
        var ordinary = Method(11, "Ordinary");
        var declining = Method(12, "Declining");
        var declaration = Method(13, "Declared");
        var second = Method(14, "Second");
        var caller = Caller(20, declaration, Await("SuspendVirtual"));
        var other = Caller(21, declaration, Await("SuspendVirtual"));
        var program = Program(
            [caller, other, Managed(lowered), Managed(ordinary), Managed(second),
                Managed(declining, Call(_runtime.Get("DeclineDirect")), Return())],
            Site(caller, declaration, lowered, ordinary, declining),
            Site(other, declaration, lowered, ordinary, declining, second));

        var result = Reducer().Reduce(program, ReachabilityRoots.Empty);

        Assert.Equal([ordinary.CanonicalName, second.CanonicalName], result.Keys.Order(StringComparer.Ordinal));
        var declines = result.Values.Select(body => Assert.IsType<CilOperand.MethodInstance>(body.Instructions[0].Operand).Value).ToArray();
        Assert.All(declines, decline => Assert.Equal("DeclineDirect", decline.Definition.Name));
        Assert.Same(declines[0], declines[1]);
        Assert.Equal(Managed(ordinary).Body.Instructions.Length + 1, result[ordinary.CanonicalName].Instructions.Length);
    }

    // A call no lowered override takes drops its request, unless the analysis is held to a whole program in which the
    // caller kept one: there the request stays and the ordinary target declines it. A kept request is recorded.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeldCallerKeepsItsRequest(bool held)
    {
        var ordinary = Method(11, "Ordinary");
        var declaration = Method(13, "Declared");
        var caller = Caller(20, declaration, Await("SuspendVirtual"));
        var facts = new ProgramFactRecorder(held
            ? new ProgramFactAnswers(OwnershipObserved: true, ContextsMayChange: true, MembersMayChangeStructs: true,
                [caller.Method.CanonicalName])
            : null);

        var result = VirtualDirectCallProgramReducerFactory.Create(_runtime, _runtime, new Delegates(), new Intrinsics(), facts)
            .Reduce(Program([caller, Managed(ordinary)], Site(caller, declaration, ordinary)), ReachabilityRoots.Empty);

        Assert.Equal(held ? ordinary.CanonicalName : caller.Method.CanonicalName, Assert.Single(result).Key);
        Assert.Equal(held ? [caller.Method.CanonicalName] : [], facts.Answers.DirectVirtualCallers);
    }

    // A call to a lowered method that binds no dispatch site needs nothing.
    [Fact]
    public void ACallBoundToALoweredMethodNeedsNothing()
    {
        var lowered = Method(10, "Lowered", runtimeAsync: true);
        var caller = Caller(20, lowered, Await("SuspendVirtual"));

        Assert.Empty(Reducer().Reduce(Program([caller, Managed(lowered)]), ReachabilityRoots.Empty));
    }

    // A target that cannot decline leaves the request to the first lowered method the call reaches for a task, so the
    // call keeps none; the targets that could decline are not rewritten for it.
    [Theory]
    [InlineData("no body here")]
    [InlineData("an intrinsic")]
    [InlineData("a native import")]
    [InlineData("a JS import")]
    [InlineData("a WIT import")]
    public void ATargetThatCannotDeclineDropsTheRequest(string kind)
    {
        var lowered = Method(10, "Lowered", runtimeAsync: true);
        var ordinary = Method(11, "Ordinary");
        var blocked = Blocked(Method(12, "Blocked"), kind);
        var declaration = Method(13, "Declared");
        var caller = Caller(20, declaration, Await("SuspendVirtual"));
        ManagedMethodBody[] bodies = kind == "no body here"
            ? [caller, Managed(lowered), Managed(ordinary)]
            : [caller, Managed(lowered), Managed(ordinary), Managed(blocked)];
        var intrinsics = kind == "an intrinsic" ? new Intrinsics(blocked.Definition.Key) : new Intrinsics();

        var result = Reducer(intrinsics: intrinsics).Reduce(Program(bodies, Site(caller, declaration, lowered, ordinary, blocked)),
            ReachabilityRoots.Empty);

        AssertDowngraded(Assert.Single(result, pair => pair.Key == caller.Method.CanonicalName).Value);
        Assert.Single(result);
    }

    // The call after a request reads its targets only from a call or callvirt of a method whose own body runs: a call
    // through a delegate's Invoke, to an import, or anything else keeps no request.
    [Theory]
    [InlineData("a delegate's Invoke")]
    [InlineData("an imported method")]
    [InlineData("not a call")]
    [InlineData("a call without a method")]
    public void ACallItCannotReadDropsTheRequest(string kind)
    {
        var called = Method(10, "Called", runtimeAsync: true);
        var call = kind switch
        {
            "not a call" => new CilInstruction(0, 1, CilOperation.LoadNull, new CilOperand.None()),
            "a call without a method" => new CilInstruction(0, 1, CilOperation.CallVirtual, new CilOperand.Index(0)),
            "an imported method" => Call(Blocked(called, "a JS import"), CilOperation.CallVirtual),
            _ => Call(called, CilOperation.CallVirtual),
        };
        var delegates = kind == "a delegate's Invoke" ? new Delegates(Owner) : new Delegates();
        var caller = Managed(Method(20, "Caller"), [Call(_runtime.Get("CallDirectVirtual")), call, .. Await("SuspendVirtual")]);

        var result = Reducer(delegates: delegates).Reduce(Program([caller, Managed(called)]), ReachabilityRoots.Empty);

        AssertDowngraded(Assert.Single(result).Value);
    }

    // A dropped request's await becomes the returned task's: the lowering's IsCompleted test, suspension and result for
    // both paths become IsCompletedAt, SuspendOn (where the await suspends on the task) and GetResultAt through the task's
    // address; one suspended anywhere keeps its suspension.
    [Theory]
    [InlineData("SuspendVirtual", "SuspendOn", false)]
    [InlineData("SuspendVirtualAnywhere", "SuspendVirtualAnywhere", false)]
    [InlineData("SuspendVirtual", "SuspendOn", true)]
    public void ADroppedRequestsAwaitBecomesTheTasks(string suspension, string suspended, bool withResult)
    {
        var lowered = Method(10, "Lowered", runtimeAsync: true);
        var blocked = Blocked(Method(12, "Blocked"), "a native import");
        var declaration = Method(13, "Declared");
        var caller = Caller(20, declaration, Await(suspension, withResult));

        var result = Reducer().Reduce(Program([caller, Managed(lowered)], Site(caller, declaration, lowered, blocked)),
            ReachabilityRoots.Empty);

        var instructions = Assert.Single(result).Value.Instructions;
        Assert.Equal(
            ["nop", "callvirt Declared", "stloc", "ldloca", "IsCompletedAt", "pop", "ldnull", "ldnull", "ldc", suspended, "nop", "nop",
                "pop", "ldloca", "GetResultAt", "ret"],
            instructions.Select(Describe));
        // A task with a result takes it with the helper of its own awaited type and type argument.
        var getResult = Assert.IsType<CilOperand.MethodInstance>(instructions[^2].Operand).Value;
        Assert.Equal(withResult ? [Integer] : [], getResult.MethodArguments);
        Assert.Equal(withResult ? Integer : Void, getResult.Signature.ReturnSignatureType);
    }

    // An await the reducer does not find as the lowering wrote it (a helper missing, its temporary another local, or its
    // helpers past the next request) keeps the sequence for both paths, which serves a task too.
    [Theory]
    [InlineData("no VirtualDone")]
    [InlineData("no suspension")]
    [InlineData("no VirtualResumed")]
    [InlineData("no result")]
    [InlineData("another temporary")]
    [InlineData("a request right after")]
    public void AnAwaitWrittenOtherwiseKeepsItsSequence(string change)
    {
        var lowered = Method(10, "Lowered", runtimeAsync: true);
        var blocked = Blocked(Method(12, "Blocked"), "a native import");
        var declaration = Method(13, "Declared");
        var await = Await("SuspendVirtual");
        string? removed = change switch
        {
            "no VirtualDone" => "VirtualDone",
            "no suspension" => "SuspendVirtual",
            "no VirtualResumed" => "VirtualResumed",
            "no result" => "VirtualVoid",
            _ => null,
        };
        if (removed is not null) await = [.. await.Select(instruction => Called(instruction) == removed ? Nop() : instruction)];
        if (change == "another temporary")
            await = [.. await.Select((instruction, index) => index == 8 ? instruction with { Operand = new CilOperand.Index(1) } : instruction)];
        CilInstruction[] code = change == "a request right after"
            ? [Call(_runtime.Get("CallDirectVirtual")), Call(declaration, CilOperation.CallVirtual), Call(_runtime.Get("CallDirectVirtual")),
                Call(lowered, CilOperation.CallVirtual), .. await]
            : [Call(_runtime.Get("CallDirectVirtual")), Call(declaration, CilOperation.CallVirtual), .. await];
        var caller = Managed(Method(20, "Caller"), code);

        var result = Reducer().Reduce(Program([caller, Managed(lowered)], Site(caller, declaration, lowered, blocked)),
            ReachabilityRoots.Empty);

        var instructions = Assert.Single(result).Value.Instructions;
        Assert.Equal("nop", Describe(instructions[0]));
        Assert.DoesNotContain(instructions, instruction => Called(instruction) is "IsCompletedAt" or "GetResultAt" or "SuspendOn");
        Assert.Equal(code.Length, instructions.Length);
    }

    private VirtualDirectCallProgramReducer Reducer(Delegates? delegates = null, Intrinsics? intrinsics = null) =>
        VirtualDirectCallProgramReducerFactory.Create(_runtime, _runtime, delegates ?? new Delegates(), intrinsics ?? new Intrinsics(),
            UnrecordedProgramFacts.Instance);

    private static void AssertDowngraded(CilMethodBody body)
    {
        Assert.Equal("nop", Describe(body.Instructions[0]));
        Assert.Contains(body.Instructions, instruction => Called(instruction) == "GetResultAt");
    }

    // The await the lowering writes after a request and its call, as far as the reducer reads it: the task in a temporary
    // (local 0), VirtualDone through its address, the suspension, VirtualResumed through the same address, the result.
    private CilInstruction[] Await(string suspension, bool withResult = false) =>
    [
        new(0, 1, CilOperation.StoreLocal, new CilOperand.Index(0)),
        new(0, 1, CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
        Call(_runtime.Get("VirtualDone", withResult)),
        new(0, 1, CilOperation.Pop, new CilOperand.None()),
        new(0, 1, CilOperation.LoadNull, new CilOperand.None()),
        new(0, 1, CilOperation.LoadNull, new CilOperand.None()),
        new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
        Call(_runtime.Get(suspension, withResult)),
        new(0, 1, CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
        Call(_runtime.Get("VirtualResumed")),
        new(0, 1, CilOperation.Pop, new CilOperand.None()),
        Call(withResult ? _runtime.Get("VirtualResult", withResult) : _runtime.Get("VirtualVoid")),
        Return(),
    ];

    private ManagedMethodBody Caller(int token, MethodInstanceModel target, CilInstruction[] await) =>
        Managed(Method(token, "Caller"), [Call(_runtime.Get("CallDirectVirtual")), Call(target, CilOperation.CallVirtual), .. await]);

    private static MethodInstanceModel Method(int token, string name, bool runtimeAsync = false)
    {
        var signature = new MethodSignatureModel(Task, []);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), name, false, signature, 1)
        {
            IsVirtual = true,
            IsRuntimeAsync = runtimeAsync,
        };
        return new(definition, Owner, [], signature);
    }

    private static MethodInstanceModel Blocked(MethodInstanceModel method, string kind)
    {
        var definition = kind switch
        {
            "a native import" => method.Definition with { NativeImport = new NativeImportDeclaration("lib", "f", default, IsVarArg: false, HasMarshalling: false, null) },
            "a JS import" => method.Definition with { JSImport = new InteropImportDeclaration("f", null) },
            "a WIT import" => method.Definition with { WitImport = new WitImportDeclaration("f", "m") },
            _ => method.Definition,
        };
        return method with { Definition = definition };
    }

    private static ManagedMethodBody Managed(MethodInstanceModel method, params CilInstruction[] instructions)
    {
        CilInstruction[] code = instructions.Length == 0 ? [Return()] : instructions;
        var offset = 0;
        var numbered = code.Select(instruction => instruction with { Offset = offset, NextOffset = ++offset }).ToImmutableArray();
        var body = new CilMethodBody(method.Definition, 8, [CliValueKind.ManagedReference, CliValueKind.ManagedReference], numbered)
        {
            MethodInstance = method,
        };
        return new(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    private static ReachableProgram Program(IEnumerable<ManagedMethodBody> bodies, params DispatchCallSiteModel[] sites) =>
        new(null, bodies.ToImmutableDictionary(body => body.Method.Definition.Key).ToProgramDictionary(), [], [], [], [], [], [],
            ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, [])
        {
            DispatchCallSites = sites.ToImmutableDictionary(site => site.Key, StringComparer.Ordinal).ToProgramDictionary(),
        };

    // The site of the call after the caller's first request (offset 1).
    private static DispatchCallSiteModel Site(ManagedMethodBody caller, MethodInstanceModel declaration, params MethodInstanceModel[] targets) =>
        new(caller.Method.CanonicalName, 1, declaration, [.. targets.Select(target => new DispatchTargetModel(Owner, target))]);

    private static CilInstruction Call(MethodInstanceModel method, CilOperation operation = CilOperation.Call) =>
        new(0, 1, operation, new CilOperand.MethodInstance(method));

    private static CilInstruction Return() => new(0, 1, CilOperation.Return, new CilOperand.None());

    private static CilInstruction Nop() => new(0, 1, CilOperation.Nop, new CilOperand.None());

    private static string? Called(CilInstruction instruction) =>
        instruction.Operand is CilOperand.MethodInstance { Value: var method } ? method.Definition.Name : null;

    private static string Describe(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.Call => Called(instruction)!,
        CilOperation.CallVirtual => $"callvirt {Called(instruction)}",
        CilOperation.Nop => "nop",
        CilOperation.StoreLocal => "stloc",
        CilOperation.LoadLocalAddress => "ldloca",
        CilOperation.Pop => "pop",
        CilOperation.LoadNull => "ldnull",
        CilOperation.LoadInt32 => "ldc",
        CilOperation.Return => "ret",
        var other => other.ToString(),
    };

    // RuntimeAsync's helpers as the reducer finds them, each taking the task (by address where the CoreLib one does), for a
    // Task and for a Task<T>.
    private sealed class Runtime : ITypeFinder, IMethodRepository
    {
        private readonly Dictionary<EntityKey, MethodDefinitionModel> _methods = [];
        private readonly TypeDefinitionModel _type;

        public Runtime()
        {
            var task = CliTypeIdentity.ManagedByReference(Task);
            var parameter = CliTypeIdentity.GenericParameter(method: true, 0);
            var taskOf = CliTypeIdentity.GenericInstantiation(
                CliTypeIdentity.Named(Assembly, "System.Threading.Tasks", "Task`1", false), [parameter]);
            (string Name, int Arity, CliTypeIdentity Result, CliTypeIdentity[] Parameters)[] helpers =
            [
                ("CallDirectVirtual", 0, Void, []),
                ("DeclineDirect", 0, Void, []),
                ("VirtualDone", 0, Boolean, [task]),
                ("IsCompletedAt", 0, Boolean, [task]),
                ("SuspendVirtual", 0, Void, [Task, Frame, Integer]),
                ("SuspendVirtualAnywhere", 0, Void, [Task, Frame, Integer]),
                ("SuspendOn", 0, Void, [Task, Frame, Integer]),
                ("VirtualResumed", 0, Boolean, [task]),
                ("VirtualVoid", 0, Void, []),
                ("GetResultAt", 0, Void, [task]),
                ("SuspendOn", 0, Void, [Frame, Frame, Integer]),
                ("VirtualDone", 1, Boolean, [CliTypeIdentity.ManagedByReference(taskOf)]),
                ("IsCompletedAt", 1, Boolean, [CliTypeIdentity.ManagedByReference(taskOf)]),
                ("SuspendVirtual", 1, Void, [taskOf, Frame, Integer]),
                ("SuspendOn", 1, Void, [taskOf, Frame, Integer]),
                ("VirtualResult", 1, parameter, []),
                ("GetResultAt", 1, parameter, [CliTypeIdentity.ManagedByReference(taskOf)]),
            ];
            var token = 0x06000100;
            foreach (var (name, arity, result, parameters) in helpers)
            {
                var key = new EntityKey(Assembly, token++);
                _methods[key] = new MethodDefinitionModel(key, new(Assembly, 0x02000010), name, true,
                    new MethodSignatureModel(result, [.. parameters]), 1)
                { GenericArity = arity };
            }
            _type = new TypeDefinitionModel(new(Assembly, 0x02000010), "System.Runtime.CompilerServices", "RuntimeAsync", false, [],
                [.. _methods.Keys]);
        }

        // The helper of the name for a Task, or for a Task<int>.
        public MethodInstanceModel Get(string name, bool withResult = false)
        {
            var definition = _methods.Values.First(method => method.Name == name && method.GenericArity == (withResult ? 1 : 0));
            return withResult
                ? new(definition, RuntimeType, [Integer], definition.Signature.Substitute([], [Integer]))
                : new(definition, RuntimeType, [], definition.Signature);
        }

        public TypeDefinitionModel FindType(string fullName, string feature) =>
            fullName == "System.Runtime.CompilerServices.RuntimeAsync" ? _type : throw new KeyNotFoundException(fullName);

        public MethodDefinitionModel GetMethod(EntityKey key) => _methods[key];
    }

    private sealed class Delegates(params CliTypeIdentity[] delegates) : IDelegateTypeRecognizer
    {
        public bool Recognize(CliTypeIdentity type) => delegates.Contains(type);
    }

    private sealed class Intrinsics(params EntityKey[] keys) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return keys.Contains(method);
        }
    }
}
