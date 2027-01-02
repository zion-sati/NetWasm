// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NetWasm.Compiler.Tests.Analysis.StaticArrays.StaticArrayTestSupport;

// A method whose every return returns the same null or int32 has its callers read that constant after the call, which
// stays; anything else, and any body that is not what runs, leaves the calls alone.
public sealed class ConstantReturnTests
{
    private static readonly AssemblyIdentity Fixture = new("ConstantReturns");
    private static readonly EntityKey OwnerKey = new(Fixture, 0x02000001);
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Fixture, "Fixture", "Owner", false);
    private static int s_nextMethod = 1;

    [Theory]
    [InlineData("null", CliValueKind.ManagedReference, true, 0)]
    [InlineData("int", CliValueKind.I4, false, 7)]
    [InlineData("local", CliValueKind.I4, false, 3)]
    [InlineData("stored argument", CliValueKind.I4, false, 5)]
    [InlineData("both paths", CliValueKind.I4, false, 1)]
    [InlineData("past nops", CliValueKind.ManagedReference, true, 0)]
    [InlineData("dead branches", CliValueKind.ManagedReference, true, 0)]
    public void EveryReturnOfOneConstantIsThatConstant(string shape, CliValueKind kind, bool isNull, int value)
    {
        var body = Callee(kind, Returning(shape));

        Assert.Equal(isNull ? KnownConstant.Null : KnownConstant.Int32(value), Finder().Find(body));
    }

    [Theory]
    [InlineData("paths differ")]
    [InlineData("argument")]
    [InlineData("branched ret")]
    [InlineData("branched nop")]
    [InlineData("nothing before")]
    [InlineData("no return")]
    [InlineData("null as int")]
    [InlineData("int as reference")]
    [InlineData("long")]
    public void ReturnsThatDifferOrAreNotKnownGiveNothing(string shape)
    {
        var kind = shape switch
        {
            "int as reference" => CliValueKind.ManagedReference,
            "long" => CliValueKind.I8,
            _ => CliValueKind.I4,
        };
        var instructions = shape switch
        {
            "null as int" => Returning("null"),
            "int as reference" or "long" => Returning("int"),
            _ => Returning(shape),
        };

        Assert.Null(Finder().Find(Callee(kind, instructions)));
    }

    // Bodies that are not what runs: an intrinsic, a method the compiler implements, a runtime-async method (its ret
    // gives the awaited value), the bodies made for one, a feature switch's getter, a JSImport, an UnsafeAccessor and a
    // method without IL.
    [Theory]
    [InlineData("intrinsic")]
    [InlineData("registered")]
    [InlineData("runtime async")]
    [InlineData("runtime async body")]
    [InlineData("runtime async body of")]
    [InlineData("resumer")]
    [InlineData("feature switch")]
    [InlineData("fact query")]
    [InlineData("no IL")]
    public void BodiesThatAreNotWhatRunsGiveNothing(string marker)
    {
        var body = Callee(CliValueKind.I4, Returning("int"));
        var definition = marker switch
        {
            "intrinsic" => body.Method with { IsIntrinsic = true },
            "runtime async" => body.Method with { IsRuntimeAsync = true },
            "runtime async body" => body.Method with { RuntimeAsyncBody = new EntityKey(Fixture, 0x06000999) },
            "runtime async body of" => body.Method with { RuntimeAsyncBodyOf = new EntityKey(Fixture, 0x06000999) },
            "resumer" => body.Method with { RuntimeAsyncResumer = new EntityKey(Fixture, 0x06000999) },
            "feature switch" => body.Method with { FeatureSwitch = "Fixture.Switch" },
            "no IL" => body.Method with { RelativeVirtualAddress = 0 },
            _ => body.Method,
        };
        var registry = new Registry(marker == "registered" ? body.Method.Key : null);
        var queries = new Queries(marker == "fact query" ? body.Method.Key : null);

        Assert.Null(Finder(registry, queries).Find(body with { Method = definition }));
    }

    [Fact]
    public void CallersReadTheConstantAfterTheCallThatStays()
    {
        var callee = Callee(CliValueKind.ManagedReference, Returning("null"));
        var other = Callee(CliValueKind.I4, Returning("argument"));
        var virtualCallee = Callee(CliValueKind.I4, Returning("int"), isVirtual: true);
        var caller = Caller(
            I(0, CilOperation.Call, Operand(callee)),
            I(0, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(0, CilOperation.LoadNull),
            I(0, CilOperation.CallVirtual, Operand(callee)),
            I(0, CilOperation.Pop),
            I(0, CilOperation.CallVirtual, Operand(virtualCallee)),
            I(0, CilOperation.Pop),
            I(0, CilOperation.Call, Operand(other)),
            I(0, CilOperation.Return));
        var rewrites = new Recording();

        var reduced = new ConstantReturnProgramReducer(Finder(), rewrites).Reduce(Program(callee, other, virtualCallee, caller),
            ReachabilityRoots.Empty);

        var rewritten = Assert.Single(reduced).Value;
        Assert.Equal(
            [CilOperation.Call, CilOperation.Pop, CilOperation.LoadNull, CilOperation.StoreLocal, CilOperation.LoadNull,
             CilOperation.CallVirtual, CilOperation.Pop, CilOperation.CallVirtual, CilOperation.Pop, CilOperation.Call,
             CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Single(rewrites.Bodies);
    }

    [Fact]
    public void AnInt32ReturnIsPushedAsItsValue()
    {
        var callee = Callee(CliValueKind.I4, Returning("int"));
        var caller = Caller(I(0, CilOperation.Call, Operand(callee)), I(0, CilOperation.Return));

        var rewritten = new ConstantReturnProgramReducer(Finder(), new Recording())
            .Reduce(Program(callee, caller), ReachabilityRoots.Empty)[caller.MethodInstance!.CanonicalName];

        Assert.Equal(new CilOperand.ConstantI4(7), rewritten.Instructions[2].Operand);
    }

    // Inner returns 7, Middle returns Inner's result and Outer Middle's: once Middle reads 7 after its call it returns 7
    // too, and so on up the chain, all in one reduction rather than one rebuild of the program per method. A caller of
    // two of them is rewritten once per wave that knows a new one.
    [Fact]
    public void AChainOfConstantReturnsSettlesInOneReduction()
    {
        var inner = Callee(CliValueKind.I4, Returning("int"));
        var middle = Callee(CliValueKind.I4, [I(0, CilOperation.Call, Operand(inner)), I(0, CilOperation.Return)]);
        var outer = Callee(CliValueKind.I4, [I(0, CilOperation.Call, Operand(middle)), I(0, CilOperation.Return)]);
        // A constant return of its own that also calls one: rewritten, and already known.
        var known = Callee(CliValueKind.I4,
        [
            I(0, CilOperation.Call, Operand(inner)),
            I(0, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            I(0, CilOperation.Return),
        ]);
        var caller = Caller(
            I(0, CilOperation.Call, Operand(outer)),
            I(0, CilOperation.Pop),
            I(0, CilOperation.Call, Operand(inner)),
            I(0, CilOperation.Call, Operand(inner)),
            I(0, CilOperation.Pop),
            I(0, CilOperation.Pop),
            I(0, CilOperation.Call, Operand(outer)),
            I(0, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(0, CilOperation.Return));
        var rewrites = new Recording();

        var reduced = new ConstantReturnProgramReducer(Finder(), rewrites)
            .Reduce(Program(outer, caller, middle, inner, known), ReachabilityRoots.Empty);

        Assert.Equal(
            new[] { middle, outer, caller, known }.Select(static body => body.MethodInstance!.CanonicalName).Order(),
            reduced.Keys.Order());
        foreach (var rewritten in new[] { middle, outer })
        {
            Assert.Equal([CilOperation.Call, CilOperation.Pop, CilOperation.LoadInt32, CilOperation.Return],
                reduced[rewritten.MethodInstance!.CanonicalName].Instructions.Select(static instruction => instruction.Operation));
        }
        // The caller: inner's first call (the one not dropped) is rewritten in the first wave, outer's second in the third;
        // the calls whose results are dropped stay.
        Assert.Equal(
            [CilOperation.Call, CilOperation.Pop, CilOperation.Call, CilOperation.Pop, CilOperation.LoadInt32,
             CilOperation.Call, CilOperation.Pop, CilOperation.Pop, CilOperation.Call, CilOperation.Pop,
             CilOperation.LoadInt32, CilOperation.StoreLocal, CilOperation.Return],
            reduced[caller.MethodInstance!.CanonicalName].Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(5, rewrites.Bodies.Count);
    }

    [Fact]
    public void AProgramWithoutConstantReturnsIsLeftAlone()
    {
        var callee = Callee(CliValueKind.I4, Returning("argument"));
        var caller = Caller(I(0, CilOperation.Call, Operand(callee)), I(0, CilOperation.Return));

        Assert.Empty(new ConstantReturnProgramReducer(Finder(), new Recording()).Reduce(Program(callee, caller),
            ReachabilityRoots.Empty));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var flow = Flow();
        var running = new RunningBodyClassifier(new Registry(null), new Queries(null), new Markers(null));
        Assert.Throws<ArgumentNullException>(() => new ConstantReturnFinder(null!, flow, running, new ReachedInstructionFinder()));
        Assert.Throws<ArgumentNullException>(() => new ConstantReturnFinder(graphs, null!, running, new ReachedInstructionFinder()));
        Assert.Throws<ArgumentNullException>(() => new ConstantReturnFinder(graphs, flow, null!, new ReachedInstructionFinder()));
        Assert.Throws<ArgumentNullException>(() => new ConstantReturnFinder(graphs, flow, running, null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
        Assert.Throws<ArgumentNullException>(() => new ConstantReturnProgramReducer(null!, new Recording()));
        Assert.Throws<ArgumentNullException>(() => new ConstantReturnProgramReducer(Finder(), null!));
        var reducer = new ConstantReturnProgramReducer(Finder(), new Recording());
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(Program(), null!));
    }

    private static CilInstruction[] Returning(string shape) => shape switch
    {
        "null" => [I(0, CilOperation.LoadNull), I(0, CilOperation.Return)],
        "int" => [I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(7)), I(0, CilOperation.Return)],
        "local" =>
        [
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), I(0, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(0, CilOperation.Nop), I(0, CilOperation.LoadLocal, new CilOperand.Index(0)), I(0, CilOperation.Return),
        ],
        "both paths" or "paths differ" =>
        [
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), I(0, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(0, CilOperation.Return),
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(shape == "both paths" ? 1 : 2)), I(0, CilOperation.Return),
        ],
        "argument" => [I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), I(0, CilOperation.Return)],
        "stored argument" =>
        [
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(5)), I(0, CilOperation.StoreArgument, new CilOperand.Index(0)),
            I(0, CilOperation.Nop), I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), I(0, CilOperation.Return),
        ],
        "branched ret" =>
        [
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(0, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)), I(0, CilOperation.Nop), I(0, CilOperation.Return),
        ],
        "no return" => [I(0, CilOperation.LoadNull), I(0, CilOperation.Throw)],
        // Debug IL's shape after the optimizer: the null's ret past a nop, and a ret after it that nothing reaches.
        "past nops" =>
        [
            I(0, CilOperation.LoadNull), I(0, CilOperation.Nop), I(0, CilOperation.Return), I(0, CilOperation.Nop),
            I(0, CilOperation.Return),
        ],
        "branched nop" =>
        [
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(0, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)), I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            I(0, CilOperation.Nop), I(0, CilOperation.Return),
        ],
        "nothing before" => [I(0, CilOperation.Nop), I(0, CilOperation.Return)],
        // A fold's leftovers past the null's ret: branches that nothing reaches, one into a ret, enter nothing.
        "dead branches" =>
        [
            I(0, CilOperation.LoadNull), I(0, CilOperation.Return), I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(0, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)), I(0, CilOperation.Nop), I(0, CilOperation.Return),
            I(0, CilOperation.Nop), I(0, CilOperation.Branch, new CilOperand.BranchTarget(2)),
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    private static CilMethodBody Callee(CliValueKind kind, CilInstruction[] instructions, bool isVirtual = false)
    {
        var signature = MethodSignatureModel.Create(kind, CliValueKind.I4);
        var definition = new MethodDefinitionModel(new(Fixture, 0x06000000 + s_nextMethod++), OwnerKey, "Callee", true, signature, 1)
        {
            IsVirtual = isVirtual,
        };
        return Body(definition, signature, [CliValueKind.I4], instructions);
    }

    private static CilMethodBody Caller(params CilInstruction[] instructions)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var definition = new MethodDefinitionModel(new(Fixture, 0x06000000 + s_nextMethod++), OwnerKey, "Caller", true, signature, 1);
        return Body(definition, signature, [CliValueKind.ManagedReference], instructions);
    }

    private static CilMethodBody Body(MethodDefinitionModel definition, MethodSignatureModel signature,
        ImmutableArray<CliValueKind> locals, CilInstruction[] instructions)
    {
        var numbered = instructions.Select((instruction, index) => instruction with { Offset = index, NextOffset = index + 1 });
        return new CilMethodBody(definition, 8, locals, [.. numbered])
        {
            MethodInstance = new MethodInstanceModel(definition, Owner, [], signature),
        };
    }

    private static CilOperand.MethodInstance Operand(CilMethodBody callee) => new(callee.MethodInstance!);

    private static ReachableProgram Program(params CilMethodBody[] bodies) => new(null,
        bodies.ToImmutableDictionary(body => body.Method.Key, body => Managed(body)).ToProgramDictionary(), [], [], [], [], [], [],
        ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);

    private static ConstantValueFlow Flow() => new(new StackEffectResolver(OperandCalledMethodResolver.Instance), UnreadStaticArrayLengths.Instance);

    private static ConstantReturnFinder Finder(Registry? registry = null, Queries? queries = null) =>
        new(new ControlFlowGraphBuilderFactory().Create(), Flow(),
            new RunningBodyClassifier(registry ?? new Registry(null), queries ?? new Queries(null), new Markers(null)),
            new ReachedInstructionFinder());

    private sealed class Queries(EntityKey? query) : IProgramFactQueries
    {
        public bool IsQuery(MethodDefinitionModel method) => method.Key == query;
    }

    private sealed class Registry(EntityKey? intrinsic) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic value)
        {
            value = default;
            return method == intrinsic;
        }
    }

    private sealed class Recording : IMethodSpecializer
    {
        public List<CilMethodBody> Bodies { get; } = [];

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Bodies.Add(body);
            return body;
        }
    }
}
