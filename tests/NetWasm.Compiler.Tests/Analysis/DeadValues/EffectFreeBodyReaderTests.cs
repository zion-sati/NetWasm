// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.DeadValues;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.DeadValues;

using static EffectFreeTestSupport;

// A body that does nothing a caller could tell but return names the methods it calls directly, which must do nothing
// either; one that may do something whatever they do is null: its body is not what runs, it takes a lock, its call runs
// a class constructor, it has a protected region, an instruction it can reach has an effect, or a loop of it may not end.
// A method counts only when it is static and passes the collector nothing to trace, NoInlining or not.
public sealed class EffectFreeBodyReaderTests
{
    private static readonly MethodInstanceModel Callee = Method(10);
    private static readonly MethodInstanceModel Other = Method(11);
    private static readonly CilOperand StaticField = new CilOperand.Entity(new(Assembly, 0x04000001));

    [Theory]
    [InlineData("pure leaf", "")]
    [InlineData("calls", "M10 M11")]
    [InlineData("same callee twice", "M10")]
    [InlineData("constant division", "")]
    [InlineData("unreachable effect", "")]
    [InlineData("NoInlining with values", "")]
    [InlineData("NoInlining with a vector", "")]
    [InlineData("throwing division", null)]
    [InlineData("static field read", null)]
    [InlineData("callvirt", null)]
    [InlineData("suspending call", null)]
    [InlineData("throw", null)]
    [InlineData("protected region", null)]
    [InlineData("NoInlining with a reference", null)]
    [InlineData("NoInlining instance method", null)]
    [InlineData("with a reference", null)]
    [InlineData("instance method", null)]
    public void ReadsWhatABodyNeeds(string shape, string? expected)
    {
        var needs = Reader().Read(Shape(shape));

        Assert.Equal(expected, needs is null ? null : string.Join(" ", needs.Select(Name).Order(StringComparer.Ordinal)));
    }

    [Theory]
    [InlineData("not running")]
    [InlineData("synchronized")]
    [InlineData("precise initializer")]
    public void MethodWhoseCallDoesMoreIsNoCandidate(string shape)
    {
        var method = Method(1, definition => shape == "synchronized" ? definition with { IsSynchronized = true } : definition);
        var reader = Reader(running: shape != "not running", initializes: shape == "precise initializer");

        Assert.Null(reader.Read(Body(method, [Arg(0), Op(CilOperation.Return)])));
    }

    [Theory]
    [InlineData(true, "")]
    [InlineData(false, null)]
    public void BodyWithLoopsNeedsThemToFinish(bool finishes, string? expected)
    {
        var loops = new Loops(finishes);
        var body = Body(Method(1), [Arg(0), Op(CilOperation.Pop), Arg(1), Branch(CilOperation.BranchIfTrue, 0), Int(0), Op(CilOperation.Return)]);

        var needs = Reader(loops: loops).Read(body);

        Assert.Equal(expected, needs is null ? null : string.Join(" ", needs));
        Assert.Equal(1, loops.Asked);
    }

    // The instructions are read first: a body with an effect never asks for a loop proof.
    [Fact]
    public void EffectIsFoundBeforeLoopsAreProven()
    {
        var loops = new Loops(true);
        var body = Body(Method(1), [Op(CilOperation.LoadStaticField) with { Operand = StaticField }, Op(CilOperation.Pop),
            Arg(1), Branch(CilOperation.BranchIfTrue, 0), Int(0), Op(CilOperation.Return)]);

        Assert.Null(Reader(loops: loops).Read(body));
        Assert.Equal(0, loops.Asked);
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var effects = Effects();
        var running = new Running(true);
        var initialization = new Initialization(false);
        var loops = new Loops(true);
        var calls = new DirectCallReader();
        Assert.Throws<ArgumentNullException>(() => new EffectFreeBodyReader(null!, running, initialization, loops, calls));
        Assert.Throws<ArgumentNullException>(() => new EffectFreeBodyReader(effects, null!, initialization, loops, calls));
        Assert.Throws<ArgumentNullException>(() => new EffectFreeBodyReader(effects, running, null!, loops, calls));
        Assert.Throws<ArgumentNullException>(() => new EffectFreeBodyReader(effects, running, initialization, null!, calls));
        Assert.Throws<ArgumentNullException>(() => new EffectFreeBodyReader(effects, running, initialization, loops, null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!));
    }

    private static ManagedMethodBody Shape(string shape)
    {
        var add = new[] { Arg(0), Arg(1), Op(CilOperation.Add), Op(CilOperation.Return) };
        CliTypeIdentity vector = CliTypeIdentity.FromStackKind(CliValueKind.V128);
        return shape switch
        {
            "pure leaf" => Body(Method(1), add),
            "calls" => Body(Method(1), [Arg(0), Arg(1), Call(Callee), Arg(0), Arg(1), Call(Other), Op(CilOperation.Add), Op(CilOperation.Return)]),
            "same callee twice" => Body(Method(1), [Arg(0), Arg(1), Call(Callee), Arg(0), Arg(1), Call(Callee), Op(CilOperation.Add),
                Op(CilOperation.Return)]),
            "constant division" => Body(Method(1), [Arg(0), Int(5), Op(CilOperation.Divide), Op(CilOperation.Return)]),
            "unreachable effect" => Body(Method(1), [Arg(0), Op(CilOperation.Return), Op(CilOperation.LoadStaticField) with { Operand = StaticField },
                Op(CilOperation.Return)]),
            "NoInlining with values" => Body(Method(1, NoInlining), add),
            "NoInlining with a vector" => Body(Method(1, NoInlining, [Int32, vector]), [Arg(0), Op(CilOperation.Return)]),
            "throwing division" => Body(Method(1), [Arg(0), Arg(1), Op(CilOperation.Divide), Op(CilOperation.Return)]),
            "static field read" => Body(Method(1), [Op(CilOperation.LoadStaticField) with { Operand = StaticField }, Op(CilOperation.Return)]),
            "callvirt" => Body(Method(1), [Op(CilOperation.LoadNull), (CilOperation.CallVirtual, new CilOperand.MethodInstance(Method(12,
                parameters: [], isStatic: false))), Op(CilOperation.Return)]),
            "suspending call" => Body(Method(1), [Arg(0), Arg(1), Call(Callee), Op(CilOperation.Return)], suspending: [2]),
            "throw" => Body(Method(1), [Op(CilOperation.LoadNull), Op(CilOperation.Throw)]),
            "protected region" => Body(Method(1), [Op(CilOperation.Nop), Branch(CilOperation.Leave, 3), Op(CilOperation.EndFinally), Int(0),
                Op(CilOperation.Return)], [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 2, 2, 1, null, null)]),
            "NoInlining with a reference" => Body(Method(1, NoInlining, [Int32, Object]), [Arg(0), Op(CilOperation.Return)]),
            "with a reference" => Body(Method(1, parameters: [Int32, Object]), [Arg(0), Op(CilOperation.Return)]),
            "instance method" => Body(Method(1, parameters: [Int32], isStatic: false), [Arg(1), Op(CilOperation.Return)]),
            _ => Body(Method(1, NoInlining, [Int32], isStatic: false), [Arg(1), Op(CilOperation.Return)]),
        };
    }

    private static MethodDefinitionModel NoInlining(MethodDefinitionModel definition) => definition with { IsNoInlining = true };

    private static string Name(string canonicalName) =>
        canonicalName == Callee.CanonicalName ? "M10" : canonicalName == Other.CanonicalName ? "M11" : canonicalName;

    private static EffectFreeBodyReader Reader(bool running = true, bool initializes = false, IFiniteBodyProver? loops = null) =>
        new(Effects(), new Running(running), new Initialization(initializes), loops ?? new Loops(true), new DirectCallReader());

    private static InstructionEffectClassifier Effects() =>
        new(new NoIntrinsics(), new PureMathCallClassifier(), NoVersionMarks.Instance, new IntegerConstantReader());

    private sealed class Running(bool runs) : IRunningBodyClassifier
    {
        public bool Runs(MethodDefinitionModel method) => runs;
    }

    private sealed class Initialization(bool initializes) : IMethodInitializationTriggerClassifier
    {
        public bool Classify(MethodDefinitionModel method) => initializes;
    }

    // Answers every body the same; counts the bodies asked about.
    private sealed class Loops(bool finishes) : IFiniteBodyProver
    {
        public int Asked { get; private set; }

        public bool Finishes(ValidatedControlFlowGraph validated)
        {
            Asked++;
            return finishes;
        }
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
