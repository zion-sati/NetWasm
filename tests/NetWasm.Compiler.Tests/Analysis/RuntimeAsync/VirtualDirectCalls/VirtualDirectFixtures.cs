// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls;

// The methods, bodies, programs and RuntimeAsync helpers the virtual direct call actors' tests share.
internal static class VirtualDirectFixtures
{
    public static readonly AssemblyIdentity FixtureAssembly = new("VirtualDirectFixture");
    public static readonly CliTypeIdentity OwnerType = CliTypeIdentity.Named(FixtureAssembly, "Fixture", "Shapes", false);
    public static readonly CliTypeIdentity RuntimeType =
        CliTypeIdentity.Named(FixtureAssembly, "System.Runtime.CompilerServices", "RuntimeAsync", false);
    public static readonly CliTypeIdentity TaskType = CliTypeIdentity.Named(FixtureAssembly, "System.Threading.Tasks", "Task", false);
    public static readonly CliTypeIdentity FrameType =
        CliTypeIdentity.Named(FixtureAssembly, "System.Runtime.CompilerServices", "RuntimeAsyncFrame", false);
    public static readonly CliTypeIdentity VoidType = CliTypeIdentity.Primitive("void", CliValueKind.Void);
    public static readonly CliTypeIdentity BooleanType = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    public static readonly CliTypeIdentity IntegerType = CliTypeIdentity.Primitive("int", CliValueKind.I4);

    public static MethodInstanceModel Method(int token, string name, bool runtimeAsync = false)
    {
        var signature = new MethodSignatureModel(TaskType, []);
        var definition = new MethodDefinitionModel(new(FixtureAssembly, 0x06000000 + token), new(FixtureAssembly, 0x02000001), name, false,
            signature, 1)
        {
            IsVirtual = true,
            IsRuntimeAsync = runtimeAsync,
        };
        return new(definition, OwnerType, [], signature);
    }

    // The method as one of the kinds whose own body does not run, or as it was.
    public static MethodInstanceModel Blocked(MethodInstanceModel method, string kind)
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

    public static ManagedMethodBody Managed(MethodInstanceModel method, params CilInstruction[] instructions)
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

    public static ReachableProgram Program(IEnumerable<ManagedMethodBody> bodies, params DispatchCallSiteModel[] sites) =>
        Program(bodies, [], sites);

    public static ReachableProgram Program(
        IEnumerable<ManagedMethodBody> bodies,
        IEnumerable<ManagedMethodBody> constructed,
        params DispatchCallSiteModel[] sites) =>
        new(null, bodies.ToImmutableDictionary(body => body.Method.Definition.Key).ToProgramDictionary(), [], [], [], [], [], [],
            ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, [])
        {
            ConstructedMethods = constructed.ToImmutableDictionary(body => body.Method.CanonicalName).ToProgramDictionary(),
            DispatchCallSites = sites.ToImmutableDictionary(site => site.Key, StringComparer.Ordinal).ToProgramDictionary(),
        };

    // The site of the call after the caller's first request (offset 1).
    public static DispatchCallSiteModel Site(ManagedMethodBody caller, MethodInstanceModel declaration, params MethodInstanceModel[] targets) =>
        new(caller.Method.CanonicalName, 1, declaration, [.. targets.Select(target => new DispatchTargetModel(OwnerType, target))]);

    public static CilInstruction Call(MethodInstanceModel method, CilOperation operation = CilOperation.Call) =>
        new(0, 1, operation, new CilOperand.MethodInstance(method));

    public static CilInstruction Return() => new(0, 1, CilOperation.Return, new CilOperand.None());

    public static CilInstruction Nop() => new(0, 1, CilOperation.Nop, new CilOperand.None());

    public static string? Called(CilInstruction instruction) =>
        instruction.Operand is CilOperand.MethodInstance { Value: var method } ? method.Definition.Name : null;

    public static string Describe(CilInstruction instruction) => instruction.Operation switch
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

    // The await the lowering writes after a request and its call, as far as the actors read it: the task in a temporary
    // (local 0), VirtualDone through its address, the suspension, VirtualResumed through the same address, the result.
    public static CilInstruction[] Await(FixtureRuntime runtime, string suspension, bool withResult = false) =>
    [
        new(0, 1, CilOperation.StoreLocal, new CilOperand.Index(0)),
        new(0, 1, CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
        Call(runtime.Get("VirtualDone", withResult)),
        new(0, 1, CilOperation.Pop, new CilOperand.None()),
        new(0, 1, CilOperation.LoadNull, new CilOperand.None()),
        new(0, 1, CilOperation.LoadNull, new CilOperand.None()),
        new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
        Call(runtime.Get(suspension, withResult)),
        new(0, 1, CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
        Call(runtime.Get("VirtualResumed")),
        new(0, 1, CilOperation.Pop, new CilOperand.None()),
        Call(withResult ? runtime.Get("VirtualResult", withResult) : runtime.Get("VirtualVoid")),
        Return(),
    ];

    // A lowered method's request, the call after it and the await of that call.
    public static ManagedMethodBody Caller(FixtureRuntime runtime, int token, MethodInstanceModel target, CilInstruction[] await) =>
        Managed(Method(token, "Caller"), [Call(runtime.Get("CallDirectVirtual")), Call(target, CilOperation.CallVirtual), .. await]);
}

// RuntimeAsync's helpers, each taking the task (by address where the CoreLib one does), for a Task and for a Task<T>.
internal sealed class FixtureRuntime : ITypeFinder, IMethodRepository
{
    private readonly Dictionary<EntityKey, MethodDefinitionModel> _methods = [];
    private readonly TypeDefinitionModel _type;

    public FixtureRuntime()
    {
        var task = CliTypeIdentity.ManagedByReference(VirtualDirectFixtures.TaskType);
        var parameter = CliTypeIdentity.GenericParameter(method: true, 0);
        var taskOf = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(VirtualDirectFixtures.FixtureAssembly, "System.Threading.Tasks", "Task`1", false), [parameter]);
        var voidType = VirtualDirectFixtures.VoidType;
        var boolean = VirtualDirectFixtures.BooleanType;
        var frame = VirtualDirectFixtures.FrameType;
        var integer = VirtualDirectFixtures.IntegerType;
        var taskType = VirtualDirectFixtures.TaskType;
        (string Name, int Arity, CliTypeIdentity Result, CliTypeIdentity[] Parameters)[] helpers =
        [
            ("CallDirectVirtual", 0, voidType, []),
            ("DeclineDirect", 0, voidType, []),
            ("VirtualDone", 0, boolean, [task]),
            ("IsCompletedAt", 0, boolean, [task]),
            ("SuspendVirtual", 0, voidType, [taskType, frame, integer]),
            ("SuspendVirtualAnywhere", 0, voidType, [taskType, frame, integer]),
            ("SuspendOn", 0, voidType, [taskType, frame, integer]),
            ("VirtualResumed", 0, boolean, [task]),
            ("VirtualVoid", 0, voidType, []),
            ("GetResultAt", 0, voidType, [task]),
            ("SuspendOn", 0, voidType, [frame, frame, integer]),
            ("VirtualDone", 1, boolean, [CliTypeIdentity.ManagedByReference(taskOf)]),
            ("IsCompletedAt", 1, boolean, [CliTypeIdentity.ManagedByReference(taskOf)]),
            ("SuspendVirtual", 1, voidType, [taskOf, frame, integer]),
            ("SuspendOn", 1, voidType, [taskOf, frame, integer]),
            ("VirtualResult", 1, parameter, []),
            ("GetResultAt", 1, parameter, [CliTypeIdentity.ManagedByReference(taskOf)]),
        ];
        var token = 0x06000100;
        foreach (var (name, arity, result, parameters) in helpers)
        {
            var key = new EntityKey(VirtualDirectFixtures.FixtureAssembly, token++);
            _methods[key] = new MethodDefinitionModel(key, new(VirtualDirectFixtures.FixtureAssembly, 0x02000010), name, true,
                new MethodSignatureModel(result, [.. parameters]), 1)
            { GenericArity = arity };
        }
        _type = new TypeDefinitionModel(new(VirtualDirectFixtures.FixtureAssembly, 0x02000010), "System.Runtime.CompilerServices",
            "RuntimeAsync", false, [], [.. _methods.Keys]);
    }

    public int FindTypeCalls { get; private set; }

    // The helper of the name for a Task, or for a Task<int>.
    public MethodInstanceModel Get(string name, bool withResult = false)
    {
        var definition = _methods.Values.First(method => method.Name == name && method.GenericArity == (withResult ? 1 : 0));
        return withResult
            ? new(definition, VirtualDirectFixtures.RuntimeType, [VirtualDirectFixtures.IntegerType],
                definition.Signature.Substitute([], [VirtualDirectFixtures.IntegerType]))
            : new(definition, VirtualDirectFixtures.RuntimeType, [], definition.Signature);
    }

    public TypeDefinitionModel FindType(string fullName, string feature)
    {
        FindTypeCalls++;
        return fullName == "System.Runtime.CompilerServices.RuntimeAsync" ? _type : throw new KeyNotFoundException(fullName);
    }

    public MethodDefinitionModel GetMethod(EntityKey key) => _methods[key];
}

internal sealed class FixtureDelegates(params CliTypeIdentity[] delegates) : IDelegateTypeRecognizer
{
    public bool Recognize(CliTypeIdentity type) => delegates.Contains(type);
}

internal sealed class FixtureIntrinsics(params EntityKey[] keys) : IRuntimeIntrinsicRegistry
{
    public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
    {
        intrinsic = default;
        return keys.Contains(method);
    }
}
