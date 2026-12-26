// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Analysis.Generations;
using NetWasm.Compiler.Analysis.RuntimeAsync;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls.VirtualDirectFixtures;

namespace NetWasm.Compiler.Tests.Analysis.EditedMethods;

public sealed class UndecidedBodyDetectorTests
{
    private static readonly MethodInstanceModel Decline = Method(9, "DeclineDirect");
    private static readonly MethodInstanceModel Request = Method(8, "CallDirectVirtual") with { DeclaringType = RuntimeType };
    private static readonly MethodInstanceModel Called = Method(7, "Called");
    private static readonly ManagedMethodBody Body = Managed(Method(1, "Edited"), Call(Request), Call(Called, CilOperation.CallVirtual), Return());

    // Where every override is lowered the request stays, and where none is, or no override runs, it goes: both without the program.
    [Theory]
    [InlineData("lowered", false, false)]
    [InlineData("lowered lowered", false, false)]
    [InlineData("written", false, false)]
    [InlineData("lowered written", false, true)]
    [InlineData("", false, false)]
    [InlineData(null, false, false)]
    [InlineData("lowered", true, true)]
    [InlineData("lowered written", true, true)]
    [InlineData("written", true, false)]
    [InlineData(null, true, false)]
    public void ARequestIsUndecidedWhereSomeOverridesTakeIt(string? overrides, bool flowLeavesTargetsOut, bool undecided)
    {
        var alone = VirtualDirectProgram(Body);
        var targets = new Targets(overrides?.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(static (kind, index) => Method(20 + index, kind, runtimeAsync: kind == "lowered")).ToArray());

        Assert.Equal(undecided, new UndecidedRequestDetector(targets, flowLeavesTargetsOut).Detect(Body, alone, Program()));
        Assert.Equal((alone, Body, Called), (targets.Asked!.Value.Program, targets.Asked.Value.Caller,
            ((CilOperand.MethodInstance)targets.Asked.Value.Call.Operand).Value));
        Assert.Equal(RuntimeAsyncVirtualRequest.RuntimeAsyncName, RuntimeType.FullName);
    }

    [Fact]
    public void ABodyWithoutARequestIsDecided()
    {
        var body = Managed(Method(1, "Edited"), Call(Called, CilOperation.CallVirtual), Return());
        var targets = new Targets([Method(20, "lowered", runtimeAsync: true)]);

        Assert.False(new UndecidedRequestDetector(targets, true).Detect(body, VirtualDirectProgram(body), Program()));
        Assert.Null(targets.Asked);
    }

    // An override that is not lowered starts with a call that declines the request, once the program has one.
    [Theory]
    [InlineData(true, false, true, "Task", true)]
    [InlineData(true, false, true, "Task&", true)]
    [InlineData(false, false, true, "Task", false)]
    [InlineData(true, true, true, "Task", false)]
    [InlineData(true, false, false, "Task", false)]
    [InlineData(true, false, true, "Shapes", false)]
    [InlineData(true, false, true, "int", false)]
    public void AnOverrideThatMayBeAwaitedIsUndecided(bool isVirtual, bool lowered, bool declines, string returned, bool undecided)
    {
        var method = Method(1, "Edited", lowered);
        var result = returned switch
        {
            "Task" => TaskType,
            "Task&" => CliTypeIdentity.SzArray(TaskType),
            "Shapes" => OwnerType,
            _ => IntegerType,
        };
        var body = Managed(method with
        {
            Definition = method.Definition with { IsVirtual = isVirtual },
            Signature = new MethodSignatureModel(result, []),
        });

        Assert.Equal(undecided, new UndecidedOverrideDetector(new Declines()).Detect(body, VirtualDirectProgram(body), declines ? Program(Decline) : Program()));
    }

    [Theory]
    [InlineData(".ctor", false, true)]
    [InlineData(".ctor", true, false)]
    [InlineData("Called", false, false)]
    public void AConstructorOfAClassIsUndecided(string name, bool isValueType, bool undecided)
    {
        var body = Managed(Instance(name, isValueType ? CliTypeIdentity.Named(new("App"), "", "Point", true) : OwnerType));

        Assert.Equal(undecided, new UndecidedConstructorDetector().Detect(body, VirtualDirectProgram(body), Program()));
    }

    [Theory]
    [InlineData(".ctor", false, 1, true)]
    [InlineData(".ctor", false, 0, false)]
    [InlineData(".ctor", true, 1, false)]
    [InlineData("Called", false, 1, false)]
    [InlineData(null, false, 1, false)]
    public void AMethodThatCallsAClassesConstructorIsUndecidedUnlessItsOwnObjectIsYoungThere(string? name, bool ofObject, int young, bool undecided)
    {
        var type = ofObject ? CliTypeIdentity.Named(new("NetWasm.CoreLib"), "System", "Object", false) : OwnerType;
        var references = new References(name is null ? null : Instance(name, type));

        Assert.Equal(undecided, new UndecidedConstructorCallDetector(references, new Chains(young)).Detect(Body, VirtualDirectProgram(Body), Program()));
        Assert.Same(Body.Body, references.Asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ABodyTheReductionChangesIsUndecided(bool changes)
    {
        var alone = VirtualDirectProgram(Body);
        var reducer = new Reducer(changes ? [Body] : []);

        Assert.Equal(changes, new ReducedBodyDetector(reducer).Detect(Body, alone, Program()));
        Assert.Same(alone, reducer.Asked);
    }

    [Fact]
    public void ABodyIsUndecidedWhenAnyDetectorTellsSo()
    {
        var alone = VirtualDirectProgram(Body);

        Assert.True(new AnyUndecidedBodyDetector([new Told(false), new Told(true)]).Detect(Body, alone, Program()));
        Assert.False(new AnyUndecidedBodyDetector([new Told(false)]).Detect(Body, alone, Program()));
    }

    [Fact]
    public void TheyNeedTheirInputs()
    {
        var request = new UndecidedRequestDetector(new Targets(null), false);
        var decline = new UndecidedOverrideDetector(new Declines());

        Assert.Throws<ArgumentNullException>("targets", () => new UndecidedRequestDetector(null!, false));
        Assert.Throws<ArgumentNullException>("method", () => request.Detect(null!, VirtualDirectProgram(Body), Program()));
        Assert.Throws<ArgumentNullException>("alone", () => request.Detect(Body, null!, Program()));
        Assert.Throws<ArgumentNullException>("reducer", () => new ReducedBodyDetector(null!));
        Assert.Throws<ArgumentNullException>("method", () => new UndecidedConstructorDetector().Detect(null!, VirtualDirectProgram(Body), Program()));
        Assert.Throws<ArgumentNullException>("references", () => new UndecidedConstructorCallDetector(null!, new Chains(0)));
        Assert.Throws<ArgumentNullException>("chains", () => new UndecidedConstructorCallDetector(new References(null), null!));
        Assert.Throws<ArgumentNullException>("method", () => new UndecidedConstructorCallDetector(new References(null), new Chains(0)).Detect(null!, VirtualDirectProgram(Body), Program()));
        Assert.Throws<ArgumentNullException>("decline", () => new UndecidedOverrideDetector(null!));
        Assert.Throws<ArgumentNullException>("method", () => decline.Detect(null!, VirtualDirectProgram(Body), Program()));
        Assert.Throws<ArgumentNullException>("program", () => decline.Detect(Body, VirtualDirectProgram(Body), null!));
    }

    private static ReachableProgram VirtualDirectProgram(ManagedMethodBody body) =>
        NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls.VirtualDirectFixtures.Program([body]);

    private static EditedProgram Program(params MethodInstanceModel[] methods) =>
        new([], methods.ToDictionary(static method => method.Definition.Key, static method => method.CanonicalName));

    private sealed class Targets(MethodInstanceModel[]? methods) : IVirtualCallTargetFinder
    {
        public (ReachableProgram Program, ManagedMethodBody Caller, CilInstruction Call)? Asked { get; private set; }

        public IEnumerable<MethodInstanceModel>? Find(ReachableProgram program, ManagedMethodBody caller, CilInstruction call)
        {
            Asked = (program, caller, call);
            return methods;
        }
    }

    private static MethodInstanceModel Instance(string name, CliTypeIdentity type)
    {
        var method = Method(6, name);
        return method with { Definition = method.Definition with { IsStatic = false }, DeclaringType = type };
    }

    private sealed class References(MethodInstanceModel? target) : IInstanceMethodReferenceReader
    {
        public CilMethodBody? Asked { get; private set; }

        public IEnumerable<(int Index, MethodInstanceModel Target)> Read(CilMethodBody body)
        {
            Asked = body;
            return target is null ? [] : [(0, target)];
        }
    }

    private sealed class Chains(int index) : IYoungConstructorChainReader
    {
        public IEnumerable<(int Index, MethodInstanceModel Target)> Read(MethodInstanceModel method, CilMethodBody body) => [(index, method)];
    }

    private sealed class Reducer(ManagedMethodBody[] changed) : IReachableProgramReducer
    {
        public ReachableProgram? Asked { get; private set; }

        public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
        {
            Asked = program;
            return changed.ToImmutableDictionary(static body => body.Method.CanonicalName, static body => body.Body);
        }
    }

    private sealed class Declines : IDeclineMethodFinder
    {
        public MethodInstanceModel Find() => Decline;
    }

    private sealed class Told(bool undecided) : IUndecidedBodyDetector
    {
        public bool Detect(ManagedMethodBody method, ReachableProgram alone, EditedProgram program) => undecided;
    }
}
