// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests;

// A loop that provably finishes and whose work nothing after it reads goes: counted loops up and down, with signed,
// unsigned and inclusive tests, rotated, nested, over pure Math calls, divisions that cannot throw and static fields of
// types already initialized, and loops that end only once their counter wraps around; arguments count as locals do,
// as counters, stores and results. A loop whose result is read, whose stored local or argument has its address taken,
// or whose stored argument an enclosing loop reads after it, that can throw, call, store outside its locals and
// arguments or start a type's initializer, whose counter is narrow, moves twice or conditionally, whose bound changes
// or may be the largest value, with two ways out, or inside irreducible flow, stays; so does a loop with more than 32
// levels of loops inside it. A field read through a reference has no effect only where the body's null check proof
// finds the reference non-null, as after an access or a test of it before the loop.
public sealed class DeadLoopEliminatorTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly EntityKey Owner = new(Assembly, 0x02000001);
    private static readonly EntityKey InitializedType = new(Assembly, 0x02000002);
    private static readonly EntityKey PlainType = new(Assembly, 0x02000003);
    private static readonly EntityKey InitializedField = new(Assembly, 0x04000001);
    private static readonly EntityKey PlainField = new(Assembly, 0x04000002);
    private static readonly EntityKey InstanceField = new(Assembly, 0x04000003);
    private static readonly CilOperand Instance = new CilOperand.Entity(InstanceField);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity UInt32 = CliTypeIdentity.Primitive("u4", CliValueKind.I4);
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity Float64 = CliTypeIdentity.Primitive("f8", CliValueKind.F8);
    private static readonly CliTypeIdentity Math = CliTypeIdentity.Named(CoreLib, "System", "Math", isValueType: false);
    private static readonly CliTypeIdentity ProgramMath = CliTypeIdentity.Named(Assembly, "System", "Math", isValueType: false);
    private static readonly CliTypeIdentity RuntimeImports = CliTypeIdentity.Named(CoreLib, "System.Runtime", "RuntimeImports", isValueType: false);

    // The counter, a sum, a byte, a long, a double, a bound and an unsigned counter.
    private static readonly ImmutableArray<CliTypeIdentity> Locals = [Int32, Int32, Byte, Int64, Float64, Int32, UInt32];

    // The same with an int for the byte: a byte's 0 to 255 is a bound every loop head's widening may stop at, which C#'s
    // int counters do not have.
    private static readonly ImmutableArray<CliTypeIdentity> WideLocals = [Int32, Int32, Int32, Int64, Float64, Int32, UInt32];

    private static readonly MethodDefinitionModel Exp = Method(0x10, "Exp", CliValueKind.F8, CliValueKind.F8);
    private static readonly MethodDefinitionModel LibraryExp = Method(0x13, "exp", CliValueKind.F8, CliValueKind.F8);
    private static readonly MethodDefinitionModel Effect = Method(0x11, "Effect", CliValueKind.Void);
    private static readonly MethodDefinitionModel StaticConstructor = Method(0x12, ".cctor", CliValueKind.Void);

    public static TheoryData<string> DeadShapes() =>
    [
        "empty counted loop", "sum nothing reads", "pure Math call", "inlined Math call", "floating division", "constant divisor",
        "rotated loop", "argument bound", "counter that wraps to its bound", "nested loops", "counting down",
        "inclusive constant bound", "unsigned test", "64-bit counter", "test on the left", "brfalse of a comparison",
        "static field of a type without an initializer", "static field of a type read before the loop",
        "loop stored local read only after a store", "nest of 32 levels", "type read before a nest",
        "bound from an enclosing counter", "Trap's nest", "widened constant divisor", "argument store nothing reads",
        "argument counter", "countdown to zero", "self tail call", "call to a method recorded effect-free",
        "field read of an argument read before the loop", "field read of an argument tested before the loop",
    ];

    [Theory]
    [MemberData(nameof(DeadShapes))]
    public void DeadLoopGoes(string shape)
    {
        var body = Shape(shape);

        var rewritten = Eliminator().Rewrite(body);

        Assert.NotSame(body, rewritten);
        Assert.Equal(0, BackwardBranches(rewritten));
        Validator().Validate(Graphs().Build(rewritten));
    }

    public static TheoryData<string> LiveShapes() =>
    [
        "result read after", "stored local with its address taken", "divisor from a join", "widened divisor from a join",
        "narrow counter",
        "inclusive bound of the largest value", "inclusive bound that is not constant", "endless loop", "call with an effect",
        "program's own Math call",
        "static field store", "first read of a type with an initializer", "checked addition", "division by a variable",
        "counter moved twice", "counter moved on one arm", "bound written in the loop", "two ways out",
        "irreducible cycle inside", "volatile read", "stored argument read after", "stored argument with its address taken",
        "self tail call returning its total",
        "argument an enclosing loop reads after", "exception region", "counter's address taken",
        "test reading a field", "test of a value from another block", "counter moved by two",
        "backward jump without a loop", "inner loop not proven to finish", "value left for the exit",
        "value carried around the header", "inner loop with an effect",
        "first read of a type in an inner loop", "bound that may be the largest", "field read of an unchecked argument",
    ];

    [Theory]
    [MemberData(nameof(LiveShapes))]
    public void LiveLoopStays(string shape)
    {
        var body = Shape(shape);

        Assert.Same(body, Eliminator().Rewrite(body));
    }

    [Fact]
    public void NestPastTheBudgetKeepsItsOuterLoop()
    {
        var body = Nest(LoopFinishReader.MaximumNestHeight + 1);

        var rewritten = Eliminator().Rewrite(body);

        Assert.Equal(1, BackwardBranches(rewritten));
        Validator().Validate(Graphs().Build(rewritten));
    }

    // The eliminator costs what its method does, not its loops times their depth: in a nest of 500, 1,000 or 2,000
    // loops, of which the innermost 32 go and the rest stay, twice the loops allocate about twice as much.
    [Fact]
    public void ADeepNestCostsWhatItsMethodDoes()
    {
        var eliminator = Eliminator();
        eliminator.Rewrite(Nest(LoopFinishReader.MaximumNestHeight + 8));
        var small = Allocated(eliminator, 500);
        var medium = Allocated(eliminator, 1_000);
        var large = Allocated(eliminator, 2_000);

        Assert.True(medium < small * 3, $"500 loops: {small} bytes; 1,000: {medium}");
        Assert.True(large < medium * 3, $"1,000 loops: {medium} bytes; 2,000: {large}");
    }

    private static long Allocated(DeadLoopEliminator eliminator, int levels)
    {
        var body = Nest(levels);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var rewritten = eliminator.Rewrite(body);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(levels - LoopFinishReader.MaximumNestHeight, BackwardBranches(rewritten));
        return allocated;
    }

    [Fact]
    public void DisabledKeepsEveryLoop()
    {
        var body = Shape("empty counted loop");

        Assert.Same(body, Eliminator(enabled: false).Rewrite(body));
    }

    [Fact]
    public void BodyWithoutLoopsIsKept()
    {
        var body = Body(code => code.Op(CilOperation.LoadInt32, 0).Return());

        Assert.Same(body, Eliminator().Rewrite(body));
    }

    private static CilMethodBody Shape(string shape) => shape switch
    {
        "empty counted loop" => Body(code => code.Loop(0, static inner => inner).Zero()),
        "sum nothing reads" => Body(code => code.Loop(0, static inner => inner.Accumulate()).Zero()),
        "pure Math call" => Body(code => code.Loop(0, static inner => inner.Op(CilOperation.LoadFloat64, 1.0)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(new(Exp, Math, [], Exp.Signature))).Op(CilOperation.Pop)).Zero()),
        // Math.Exp inlined: its caller calls the C library's exp.
        "inlined Math call" => Body(code => code.Loop(0, static inner => inner.Op(CilOperation.LoadFloat64, 1.0)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(new(LibraryExp, RuntimeImports, [], LibraryExp.Signature)))
            .Op(CilOperation.Pop)).Zero()),
        // A program's own System.Math.Exp is its own, whatever it does.
        "program's own Math call" => Body(code => code.Loop(0, static inner => inner.Op(CilOperation.LoadFloat64, 1.0)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(new(Exp, ProgramMath, [], Exp.Signature))).Op(CilOperation.Pop))
            .Zero()),
        "floating division" => Body(code => code.Loop(0, static inner => inner.Op(CilOperation.LoadFloat64, 1.0)
            .Op(CilOperation.LoadFloat64, 0.0).Op(CilOperation.Divide).Local(CilOperation.StoreLocal, 4)).Zero()),
        "constant divisor" => Body(code => code.Loop(0, static inner => inner.Local(CilOperation.LoadLocal, 1)
            .Op(CilOperation.LoadInt32, 7).Op(CilOperation.Divide).Local(CilOperation.StoreLocal, 1)).Zero()),
        // A long's `x / 10`, as C# writes it: ldc.i4.s 10; conv.i8.
        "widened constant divisor" => Body(code => code.Loop(0, static inner => inner.Local(CilOperation.LoadLocal, 3)
            .Op(CilOperation.LoadInt32, 10).Op(CilOperation.ConvertInt64).Op(CilOperation.Divide).Local(CilOperation.StoreLocal, 3))
            .Zero(), WideLocals),
        "rotated loop" => Body(code => code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0).Label("start")
            .Step(0, 1).Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 10)
            .Branch(CilOperation.BranchIfLessThanSigned, "start").Zero()),
        "argument bound" => Counted(code => code.Local(CilOperation.LoadArgument, 0), CilOperation.BranchIfLessThanSigned),
        "counter that wraps to its bound" => Counted(code => code.Local(CilOperation.LoadArgument, 0),
            CilOperation.BranchIfNotEqual),
        "nested loops" => Body(code => code.Loop(0, static outer => outer.Loop(1, static inner => inner)).Zero()),
        "counting down" => Body(code => code.Op(CilOperation.LoadInt32, 10).Local(CilOperation.StoreLocal, 0)
            .Branch(CilOperation.Branch, "test").Label("start").Step(0, -1).Label("test").Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.LoadInt32, 0).Branch(CilOperation.BranchIfGreaterThanSigned, "start").Zero()),
        "inclusive constant bound" => Counted(code => code.Op(CilOperation.LoadInt32, 9),
            CilOperation.BranchIfLessThanOrEqualSigned),
        "unsigned test" => Counted(code => code.Local(CilOperation.LoadArgument, 0), CilOperation.BranchIfLessThanUnsigned,
            counter: 6),
        "64-bit counter" => Body(code => code.Op(CilOperation.LoadInt64, 0).Local(CilOperation.StoreLocal, 3)
            .Branch(CilOperation.Branch, "test").Label("start").Local(CilOperation.LoadLocal, 3)
            .Op(CilOperation.LoadInt64, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 3).Label("test")
            .Local(CilOperation.LoadLocal, 3).Op(CilOperation.LoadInt64, 1000).Branch(CilOperation.BranchIfLessThanSigned, "start")
            .Zero()),
        "test on the left" => Body(code => code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Branch(CilOperation.Branch, "test").Label("start").Op(CilOperation.LoadInt32, 1).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0).Label("test").Op(CilOperation.LoadInt32, 10)
            .Local(CilOperation.LoadLocal, 0).Branch(CilOperation.BranchIfGreaterThanSigned, "start").Zero()),
        "brfalse of a comparison" => Body(code => code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Label("test").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 10).Op(CilOperation.CompareLessThanSigned)
            .Branch(CilOperation.BranchIfFalse, "done").Step(0, 1).Branch(CilOperation.Branch, "test").Label("done").Zero()),
        "field read of an unchecked argument" => Body(code => code.Loop(0, static inner => inner.Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.LoadField, Instance).Op(CilOperation.Pop)).Zero(), objectArgument: true),
        "field read of an argument read before the loop" => Body(code => code.Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.LoadField, Instance).Op(CilOperation.Pop).Loop(0, static inner => inner.Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.LoadField, Instance).Op(CilOperation.Pop)).Zero(), objectArgument: true),
        "field read of an argument tested before the loop" => Body(code => code.Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfFalse, "skip").Loop(0, static inner => inner.Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.LoadField, Instance).Op(CilOperation.Pop)).Label("skip").Zero(), objectArgument: true),
        "static field of a type without an initializer" => Body(code => code.Loop(0, static inner => inner
            .Op(CilOperation.LoadStaticField, new CilOperand.Entity(PlainField)).Op(CilOperation.Pop)).Zero()),
        "static field of a type read before the loop" => Body(code => code
            .Op(CilOperation.LoadStaticField, new CilOperand.Entity(InitializedField)).Op(CilOperation.Pop)
            .Loop(0, static inner => inner.Op(CilOperation.LoadStaticField, new CilOperand.Entity(InitializedField))
                .Local(CilOperation.StoreLocal, 1)).Zero()),
        // The inner loop's read needs the type, so the outer loop needs it too: it is read before the outer loop.
        "type read before a nest" => Body(code => code
            .Op(CilOperation.LoadStaticField, new CilOperand.Entity(InitializedField)).Op(CilOperation.Pop)
            .Loop(0, static outer => outer.Loop(1, static inner => inner
                .Op(CilOperation.LoadStaticField, new CilOperand.Entity(InitializedField)).Local(CilOperation.StoreLocal, 5))).Zero()),
        // for (n = 10; n <= 15; n++) for (i = 0; i <= n - 1; i++) { }: the inner bound holds 9 to 14 (BenchF's Trap).
        "bound from an enclosing counter" => Body(code => Enclosing(code, static code => code.Op(CilOperation.LoadInt32, 15),
            static code => code.Local(CilOperation.LoadLocal, 5).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Subtract)), WideLocals),
        "Trap's nest" => Body(TrapNest, WideLocals),
        "loop stored local read only after a store" => Body(code => code.Loop(0, static inner => inner.Accumulate())
            .Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocal, 1).Return()),
        "nest of 32 levels" => Nest(LoopFinishReader.MaximumNestHeight),
        "result read after" => Body(code => code.Loop(0, static inner => inner.Accumulate()).Local(CilOperation.LoadLocal, 1)
            .Return()),
        "stored local with its address taken" => Body(code => code.Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop)
            .Loop(0, static inner => inner.Accumulate()).Zero()),
        "divisor from a join" => Body(code => code.Loop(0, static inner => inner.Local(CilOperation.LoadLocal, 1)
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "constant").Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.Branch, "divide").Label("constant").Op(CilOperation.LoadInt32, 5).Label("divide")
            .Op(CilOperation.Divide).Local(CilOperation.StoreLocal, 1)).Zero()),
        // `x / (long)(c ? 10 : 0)`: the 10 ends one block and the widening starts the next, which the 0 also enters.
        "widened divisor from a join" => Body(code => code.Loop(0, static inner => inner.Local(CilOperation.LoadLocal, 3)
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "ten").Op(CilOperation.LoadInt32, 0)
            .Branch(CilOperation.Branch, "widen").Label("ten").Op(CilOperation.LoadInt32, 10).Label("widen")
            .Op(CilOperation.ConvertInt64).Op(CilOperation.Divide).Local(CilOperation.StoreLocal, 3)).Zero(), WideLocals),
        "narrow counter" => Counted(code => code.Op(CilOperation.LoadInt32, 300), CilOperation.BranchIfLessThanSigned, counter: 2),
        "inclusive bound of the largest value" => Counted(code => code.Op(CilOperation.LoadInt32, int.MaxValue),
            CilOperation.BranchIfLessThanOrEqualSigned),
        "inclusive bound that is not constant" => Counted(code => code.Local(CilOperation.LoadArgument, 0),
            CilOperation.BranchIfLessThanOrEqualSigned),
        "endless loop" => Body(code => code.Label("start").Branch(CilOperation.Branch, "start")),
        "call with an effect" => Body(code => code.Loop(0, static inner => inner
            .Op(CilOperation.Call, new CilOperand.MethodInstance(new(Effect, Math, [], Effect.Signature)))).Zero()),
        // The same call, its callee proven to do nothing but return (EffectFreeCallProgramReducer).
        "call to a method recorded effect-free" => Body(code => code.Loop(0, static inner => inner
            .Op(CilOperation.Call, new CilOperand.MethodInstance(new(Effect, Math, [], Effect.Signature)))).Zero()) with
        {
            EffectFreeCallees = [new MethodInstanceModel(Effect, Math, [], Effect.Signature).CanonicalName],
        },
        "static field store" => Body(code => code.Loop(0, static inner => inner.Op(CilOperation.LoadInt32, 1)
            .Op(CilOperation.StoreStaticField, new CilOperand.Entity(PlainField))).Zero()),
        "first read of a type with an initializer" => Body(code => code.Loop(0, static inner => inner
            .Op(CilOperation.LoadStaticField, new CilOperand.Entity(InitializedField)).Op(CilOperation.Pop)).Zero()),
        "checked addition" => Body(code => code.Loop(0, static inner => inner.Local(CilOperation.LoadLocal, 1)
            .Op(CilOperation.LoadInt32, 1).Op(CilOperation.AddChecked).Local(CilOperation.StoreLocal, 1)).Zero()),
        "division by a variable" => Body(code => code.Loop(0, static inner => inner.Local(CilOperation.LoadLocal, 1)
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.Divide).Local(CilOperation.StoreLocal, 1)).Zero()),
        "counter moved twice" => Body(code => code.Loop(0, static inner => inner.Step(0, -1)).Zero()),
        "counter moved on one arm" => Body(code => code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Label("start").Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfFalse, "test").Step(0, 1)
            .Label("test").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 10)
            .Branch(CilOperation.BranchIfLessThanSigned, "start").Zero()),
        "bound written in the loop" => Body(code => code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Label("start").Step(0, 1).Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 5)
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 5).Branch(CilOperation.BranchIfLessThanSigned, "start")
            .Zero()),
        "two ways out" => Body(code => code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Label("start").Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "early").Step(0, 1)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 10).Branch(CilOperation.BranchIfLessThanSigned, "start")
            .Op(CilOperation.LoadInt32, 1).Return().Label("early").Zero()),
        // The step runs once per iteration, but the test repeats within one, around a cycle with two ways in that is no
        // loop of its own, while its counter stays the same.
        "irreducible cycle inside" => Body(code => code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Label("header").Step(0, 1).Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "test")
            .Label("entry").Branch(CilOperation.Branch, "test")
            .Label("test").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 10)
            .Branch(CilOperation.BranchIfLessThanSigned, "stay").Branch(CilOperation.Branch, "done")
            .Label("stay").Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "entry")
            .Branch(CilOperation.Branch, "header").Label("done").Zero()),
        "volatile read" => Body(code => code.Loop(0, static inner => inner.Op(CilOperation.Volatile)
            .Op(CilOperation.LoadStaticField, new CilOperand.Entity(PlainField)).Op(CilOperation.Pop)).Zero()),
        "argument store nothing reads" => Body(code => code.Loop(0, static inner => inner.Op(CilOperation.LoadInt32, 1)
            .Local(CilOperation.StoreArgument, 0)).Zero()),
        // for (; n < 10; n++) { }, n the argument.
        "argument counter" => Body(code => code.Branch(CilOperation.Branch, "test").Label("start")
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreArgument, 0)
            .Label("test").Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 10)
            .Branch(CilOperation.BranchIfLessThanSigned, "start").Zero()),
        "stored argument read after" => Body(code => code.Loop(0, static inner => inner.Op(CilOperation.LoadInt32, 1)
            .Local(CilOperation.StoreArgument, 0)).Local(CilOperation.LoadArgument, 0).Return()),
        "stored argument with its address taken" => Body(code => code.Local(CilOperation.LoadArgumentAddress, 0)
            .Op(CilOperation.Pop).Loop(0, static inner => inner.Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreArgument, 0))
            .Zero()),
        // for (i = 10; i != 0; i--) { }, as C# tests an int against zero: brtrue of the local alone.
        "countdown to zero" => Body(code => code.Op(CilOperation.LoadInt32, 10).Local(CilOperation.StoreLocal, 0)
            .Branch(CilOperation.Branch, "test").Label("start").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1)
            .Op(CilOperation.Subtract).Local(CilOperation.StoreLocal, 0).Label("test").Local(CilOperation.LoadLocal, 0)
            .Branch(CilOperation.BranchIfTrue, "start").Zero()),
        // Run(n, total) => n == 0 ? 7 : Run(n - 1, total + n * 3) as the tail call looper leaves it, n's step computed
        // before total's store; returning total keeps the loop.
        "self tail call" => Body(code => TailCall(code).Op(CilOperation.LoadInt32, 7).Return(), parameters: 2),
        "self tail call returning its total" => Body(code => TailCall(code).Local(CilOperation.LoadArgument, 1).Return(),
            parameters: 2),
        // The outer loop stores the argument the inner one left to a static field, so neither goes.
        "argument an enclosing loop reads after" => Body(code => code.Loop(0, static outer => outer
            .Loop(1, static inner => inner.Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreArgument, 0))
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.StoreStaticField, new CilOperand.Entity(PlainField))).Zero()),
        "exception region" => Shape("empty counted loop") with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 2, 2, 1, null, null)],
        },
        "counter's address taken" => Body(code => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop)
            .Loop(0, static inner => inner).Zero()),
        "test reading a field" => Body(code => code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Label("start").Step(0, 1).Op(CilOperation.LoadStaticField, new CilOperand.Entity(PlainField))
            .Op(CilOperation.LoadInt32, 10).Branch(CilOperation.BranchIfLessThanSigned, "start").Zero()),
        // The test's left value is the counter on one way in and the unchanging sum on the other.
        "test of a value from another block" => Body(code => code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Label("start").Step(0, 1).Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "counter")
            .Local(CilOperation.LoadLocal, 1).Branch(CilOperation.Branch, "test").Label("counter").Local(CilOperation.LoadLocal, 0)
            .Label("test").Op(CilOperation.LoadInt32, 10).Branch(CilOperation.BranchIfLessThanSigned, "start").Zero()),
        "counter moved by two" => Body(code => code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Label("start").Step(0, 2).Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 11)
            .Branch(CilOperation.BranchIfNotEqual, "start").Zero()),
        "backward jump without a loop" => Body(code => code.Branch(CilOperation.Branch, "second").Label("first").Zero()
            .Label("second").Branch(CilOperation.Branch, "first")),
        // The outer loop's own blocks do nothing observable, but the loop it holds calls a method with an effect.
        "inner loop with an effect" => Body(code => code.Loop(0, static outer => outer.Loop(1, static inner => inner
            .Op(CilOperation.Call, new CilOperand.MethodInstance(new(Effect, Math, [], Effect.Signature)))))
            .Zero()),
        // Deleting the outer loop would delete the read that runs the type's initializer.
        "first read of a type in an inner loop" => Body(code => code.Loop(0, static outer => outer.Loop(1, static inner => inner
            .Op(CilOperation.LoadStaticField, new CilOperand.Entity(InitializedField)).Local(CilOperation.StoreLocal, 5))).Zero()),
        // for (n = 10; n <= arg; n++) for (i = 0; i <= n; i++) { }: n may be the largest int.
        "bound that may be the largest" => Body(code => Enclosing(code, static code => code.Local(CilOperation.LoadArgument, 0),
            static code => code.Local(CilOperation.LoadLocal, 5)), WideLocals),
        "inner loop not proven to finish" => Body(code => code.Loop(0, static outer => outer.Op(CilOperation.LoadInt32, 0)
            .Local(CilOperation.StoreLocal, 5).Label("inner").Step(5, 1).Local(CilOperation.LoadLocal, 5)
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfLessThanOrEqualSigned, "inner")).Zero()),
        // Each iteration pushes 3 and leaves with it, or drops it and goes round again.
        "value left for the exit" => Body(code => code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Label("start").Step(0, 1).Op(CilOperation.LoadInt32, 3).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.LoadInt32, 10).Branch(CilOperation.BranchIfGreaterThanOrEqualSigned, "done").Op(CilOperation.Pop)
            .Branch(CilOperation.Branch, "start").Label("done").Op(CilOperation.Pop).Zero()),
        // 5 is on the stack at the header; the test drops it, and going round pushes it again.
        "value carried around the header" => Body(code => code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Op(CilOperation.LoadInt32, 5).Label("start").Step(0, 1).Op(CilOperation.Pop).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.LoadInt32, 10).Branch(CilOperation.BranchIfGreaterThanOrEqualSigned, "done")
            .Op(CilOperation.LoadInt32, 5).Branch(CilOperation.Branch, "start").Label("done").Zero()),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    [Fact]
    public void NullArgumentsThrow()
    {
        var program = new Program();
        var graphs = Graphs();
        var stacks = Validator();
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var forests = new LoopNestForestBuilder();
        var classifiers = Classifiers(program);
        var effects = new LoopEffectSummarizer(program, program, new StaticFieldOwnerReader(program));
        var slots = new SlotAccessReader();
        var writes = new LoopWriteSummarizer(slots);
        var finishes = new LoopFinishReader(Prover(writes, slots), new ComparedValueRangesFactory(KindRanges()));
        var initialized = new InitializedLoopFinder(new StaticFieldAccessClassifier(), new StaticFieldOwnerReader(program));
        var exits = new UniqueExitBlockFinder();
        var methods = new LoopMethodBuilder();

        Assert.Throws<ArgumentNullException>(() => new DeadLoopEliminator(null!, stacks, dominance, forests, classifiers, effects, finishes, initialized, exits, writes, slots, methods, new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new DeadLoopEliminator(graphs, null!, dominance, forests, classifiers, effects, finishes, initialized, exits, writes, slots, methods, new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new DeadLoopEliminator(graphs, stacks, null!, forests, classifiers, effects, finishes, initialized, exits, writes, slots, methods, new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new DeadLoopEliminator(graphs, stacks, dominance, null!, classifiers, effects, finishes, initialized, exits, writes, slots, methods, new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new DeadLoopEliminator(graphs, stacks, dominance, forests, classifiers, null!, finishes, initialized, exits, writes, slots, methods, new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new DeadLoopEliminator(graphs, stacks, dominance, forests, classifiers, effects, null!, initialized, exits, writes, slots, methods, new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new DeadLoopEliminator(graphs, stacks, dominance, forests, classifiers, effects, finishes, null!, exits, writes, slots, methods, new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new DeadLoopEliminator(graphs, stacks, dominance, forests, classifiers, effects, finishes, initialized, null!, writes, slots, methods, new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new DeadLoopEliminator(graphs, stacks, dominance, forests, classifiers, effects, finishes, initialized, exits, null!, slots, methods, new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new DeadLoopEliminator(graphs, stacks, dominance, forests, classifiers, effects, finishes, initialized, exits, writes, null!, methods, new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new DeadLoopEliminator(graphs, stacks, dominance, forests, classifiers, effects, finishes, initialized, exits, writes, slots, null!, new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new DeadLoopEliminator(graphs, stacks, dominance, forests, null!, effects, finishes, initialized, exits, writes, slots, methods, new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new DeadLoopEliminator(graphs, stacks, dominance, forests, classifiers, effects, finishes, initialized, exits, writes, slots, methods, null!, true));
        Assert.Throws<ArgumentNullException>(() => Eliminator().Rewrite(null!));
    }

    // for (n = 10; n <= last; n++) { m = inner bound; for (i = 0; i <= m; i++) { } }, then return 0; n is local 5, m
    // local 1 and i local 0.
    private static CilBuilder Enclosing(CilBuilder code, Func<CilBuilder, CilBuilder> last, Func<CilBuilder, CilBuilder> bound) =>
        last(bound(code.Op(CilOperation.LoadInt32, 10).Local(CilOperation.StoreLocal, 5).Branch(CilOperation.Branch, "outer test")
                .Label("outer"))
            .Local(CilOperation.StoreLocal, 1).Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Branch(CilOperation.Branch, "inner test").Label("inner").Step(0, 1).Label("inner test")
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 1).Branch(CilOperation.BranchIfLessThanOrEqualSigned, "inner")
            .Step(5, 1).Label("outer test").Local(CilOperation.LoadLocal, 5))
        .Branch(CilOperation.BranchIfLessThanOrEqualSigned, "outer").Zero();

    // BenchF's Trap: for (j = 1; j <= 240000; j++) for (n = 10; n <= 15; n++) { m = n - 1; for (i = 1; i <= m; i++)
    // f += i; }, then return 0. The inner loop's bound, m, is 9 to 14.
    private static CilBuilder TrapNest(CilBuilder code) =>
        code.Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 2).Branch(CilOperation.Branch, "j test").Label("j")
            .Op(CilOperation.LoadInt32, 10).Local(CilOperation.StoreLocal, 5).Branch(CilOperation.Branch, "n test").Label("n")
            .Local(CilOperation.LoadLocal, 5).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Subtract).Local(CilOperation.StoreLocal, 1)
            .Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 0).Branch(CilOperation.Branch, "i test").Label("i")
            .Local(CilOperation.LoadLocal, 4).Local(CilOperation.LoadLocal, 0).Op(CilOperation.ConvertFloat64).Op(CilOperation.Add)
            .Local(CilOperation.StoreLocal, 4).Step(0, 1)
            .Label("i test").Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 1)
            .Branch(CilOperation.BranchIfLessThanOrEqualSigned, "i").Step(5, 1)
            .Label("n test").Local(CilOperation.LoadLocal, 5).Op(CilOperation.LoadInt32, 15)
            .Branch(CilOperation.BranchIfLessThanOrEqualSigned, "n").Step(2, 1)
            .Label("j test").Local(CilOperation.LoadLocal, 2).Op(CilOperation.LoadInt32, 240000)
            .Branch(CilOperation.BranchIfLessThanOrEqualSigned, "j").Zero();

    // for (counter = 0; counter <test> bound; counter++) { }, then return 0.
    private static CilMethodBody Counted(Func<CilBuilder, CilBuilder> bound, CilOperation test, int counter = 0) =>
        Body(code => bound(code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, counter)
                .Branch(CilOperation.Branch, "test").Label("start").Step(counter, 1).Label("test").Local(CilOperation.LoadLocal, counter))
            .Branch(test, "start").Zero());

    // levels counted loops, each the only statement of the one around it.
    private static CilMethodBody Nest(int levels)
    {
        static CilBuilder Level(CilBuilder code, int level, int levels) =>
            level == levels ? code : code.Loop(level, inner => Level(inner, level + 1, levels));
        var locals = Enumerable.Repeat(Int32, levels).ToImmutableArray();
        return Body(code => Level(code, 0, levels).Zero(), locals);
    }

    private static int BackwardBranches(CilMethodBody body) => body.Instructions.Count(static instruction =>
        instruction.Operand is CilOperand.BranchTarget { Offset: var target } && target <= instruction.Offset);

    private static DeadLoopEliminator Eliminator(bool enabled = true)
    {
        var program = new Program();
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var slots = new SlotAccessReader();
        var writes = new LoopWriteSummarizer(slots);
        return new(Graphs(), Validator(), dominance, new LoopNestForestBuilder(), Classifiers(program),
            new LoopEffectSummarizer(program, program, new StaticFieldOwnerReader(program)),
            new LoopFinishReader(Prover(writes, slots), new ComparedValueRangesFactory(KindRanges())), new InitializedLoopFinder(new StaticFieldAccessClassifier(), new StaticFieldOwnerReader(program)),
            new UniqueExitBlockFinder(), writes, slots, new LoopMethodBuilder(), new CilSlotLivenessAnalyzer(slots), enabled);
    }

    private static InstructionEffectClassifierFactory Classifiers(Program program) =>
        new(new InstructionEffectClassifier(program, new PureMathCallClassifier(), NoVersionMarks.Instance, new IntegerConstantReader()), new DirectCallReader(),
            ObjectNullCheckEliminatorFactory.Planner(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new NoCalls(), program));

    private static FiniteLoopProver Prover(ILoopWriteSummarizer writes, ISlotAccessReader slots)
    {
        var constants = new IntegerConstantReader();
        var operands = new OperandPairReader(constants);
        return new FiniteLoopProver(writes, new LoopExitTestReader(operands), new CounterStepReader(operands, constants, slots), constants,
            slots, new SlotDeclaredTypeReader(new ArgumentTypeReader()));
    }

    private static IControlFlowGraphBuilder Graphs() => new ControlFlowGraphBuilderFactory().Create();

    private static IntegerRangeAnalysis KindRanges() =>
        IntegerRangeAnalysisFactory.Create(new StackEffectResolver(new NoCalls()), NoDeclaredValueRanges.Instance);

    private static ITypedStackValidator Validator()
    {
        var program = new Program();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
    }

    // static int Run(int n): the code, which returns.
    private static CilBuilder TailCall(CilBuilder code) => code.Label("start").Local(CilOperation.LoadArgument, 0)
        .Branch(CilOperation.BranchIfFalse, "done").Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 1)
        .Op(CilOperation.Subtract).Local(CilOperation.LoadArgument, 1).Local(CilOperation.LoadArgument, 0)
        .Op(CilOperation.LoadInt32, 3).Op(CilOperation.Multiply).Op(CilOperation.Add).Local(CilOperation.StoreArgument, 1)
        .Local(CilOperation.StoreArgument, 0).Branch(CilOperation.Branch, "start").Label("done");

    // static int Run with the given number of int parameters, one by default, or of one object parameter.
    private static CilMethodBody Body(Func<CilBuilder, CilBuilder> write, ImmutableArray<CliTypeIdentity>? locals = null,
        int parameters = 1, bool objectArgument = false)
    {
        var types = locals ?? Locals;
        var signature = MethodSignatureModel.Create(CliValueKind.I4,
            objectArgument ? [CliValueKind.ManagedReference] : [.. Enumerable.Repeat(CliValueKind.I4, parameters)]);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), Owner, "Run", true, signature, 1);
        return new(method, 8, [.. types.Select(local => local.StackKind)], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = types,
        };
    }

    private static MethodDefinitionModel Method(int token, string name, CliValueKind result, params CliValueKind[] parameters) =>
        new(new(Assembly, 0x06000000 + token), Owner, name, true, MethodSignatureModel.Create(result, parameters), 1);

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository, IRuntimeIntrinsicRegistry
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => key == InitializedType
            ? new(key, "Fixture", "Initialized", false, [InitializedField], [StaticConstructor.Key])
            : new(key, "Fixture", "Plain", false, [PlainField], []);

        public FieldDefinitionModel GetField(EntityKey key) => key == InitializedField
            ? new(key, InitializedType, "Value", CliValueKind.I4, true)
            : new(key, PlainType, "Value", CliValueKind.I4, key != InstanceField);

        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new[] { Exp, Effect, StaticConstructor }.Single(method => method.Key == key);

        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}

// The statements the dead loop tests compose.
internal static class DeadLoopCil
{
    extension(CilBuilder code)
    {
        // local += step.
        public CilBuilder Step(int local, int step) => code.Local(CilOperation.LoadLocal, local).Op(CilOperation.LoadInt32, step)
            .Op(CilOperation.Add).Local(CilOperation.StoreLocal, local);

        // sum += counter.
        public CilBuilder Accumulate() => code.Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.Add).Local(CilOperation.StoreLocal, 1);

        // return 0.
        public CilBuilder Zero() => code.Op(CilOperation.LoadInt32, 0).Return();
    }
}
