// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// The by-reference loop versioner over in-memory bodies: `for (i = 0; i < count; i += step) sum ^= Unsafe.Add(ref first,
// i)` gets a tested copy whose read is marked, and shapes it cannot prove keep their loop as it is. The compilation tests
// (ByRefLoopVersioningCompilationTests, NullManagedAddressCompilationTests) hold what the copies compute and throw.
public sealed class ByRefLoopVersionerTests
{
    private static readonly AssemblyIdentity Assembly = new("ByRefLoopVersionerUnitTests");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Reference = CliTypeIdentity.ManagedByReference(Int32);
    private static readonly MethodInstanceModel Add = Method(0x06000001, "Add", Reference, [Reference, Int32], [Int32]);
    private static readonly MethodInstanceModel NonZero = Method(0x06000002, "NonZeroAddress", Reference, [Reference], [Int32]);
    private static readonly MethodDefinitionModel Owner =
        new(new(Assembly, 0x06000010), new(Assembly, 0x02000001), "Run", true, new MethodSignatureModel(Int32, [Reference, Int32]), 2);

    [Fact]
    public void ACountedLoopGetsATestedCopyWhoseReadIsMarked()
    {
        var body = Body(Loop(step: 1));

        var versioned = Versioner().Rewrite(body);

        Assert.NotSame(body, versioned);
        Assert.Equal(1, versioned.Instructions.Count(static instruction => instruction.Operand is CilOperand.MethodInstance { Value: var method } &&
            method == NonZero));
        // The copy counts with a local of its own.
        Assert.Equal(body.Locals.Length + 1, versioned.Locals.Length);
    }

    // The copy keeps each loop instruction's call site: its call of Unsafe.Add is the loop's.
    [Fact]
    public void TheCopyKeepsTheLoopsCallSites()
    {
        var body = CallSiteStamps.Stamp(Body(Loop(step: 1)));

        var versioned = Versioner().Rewrite(body);

        // The loop runs from its head (3) to its branch back (17).
        Assert.Equal(Enumerable.Range(0, 20).Select(static index => index is >= 3 and <= 17 ? 2 : 1),
            Enumerable.Range(0, 20).Select(index => CallSiteStamps.Copies(body, versioned, index)));
    }

    // The copy reports the loop's lines: its read reports the original read's offset, not that of the entry branch the
    // copy is spliced in for, so a frame in the copy reads as O0's.
    [Fact]
    public void TheCopyReportsTheLoopsLines()
    {
        var body = Body(Loop(step: 1));

        var versioned = Versioner().Rewrite(body).Instructions;

        var marks = Enumerable.Range(1, versioned.Length - 1).Where(index =>
            versioned[index].Operand is CilOperand.MethodInstance { Value: var method } && method == NonZero).ToArray();
        Assert.Single(marks);
        Assert.All(marks, mark => Assert.Contains(body.Instructions, original => original.Offset == versioned[mark - 1].LineOffset &&
            original.Operation == versioned[mark - 1].Operation && original.Operand == versioned[mark - 1].Operand));
    }

    // A counter rising by more than 1 must not wrap past int.MaxValue below the bound: the test compares the bound with
    // int.MaxValue - step + 1.
    [Fact]
    public void ACounterSteppingByMoreThanOneTestsThatItCannotWrap()
    {
        var versioned = Versioner().Rewrite(Body(Loop(step: 2)));

        Assert.Contains(Enumerable.Range(0, versioned.Instructions.Length - 1), index =>
            versioned.Instructions[index] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: int.MaxValue - 1 } } &&
            versioned.Instructions[index + 1].Operation == CilOperation.CompareGreaterThanSigned);
    }

    [Theory]
    [InlineData("a jump into the body")]
    [InlineData("an inner back edge")]
    [InlineData("disabled")]
    public void ALoopItCannotProveStaysAsItIs(string shape)
    {
        var body = Body(shape switch
        {
            "a jump into the body" => Loop(step: 1, intoBody: true),
            "an inner back edge" => Loop(step: 1, innerBack: true),
            _ => Loop(step: 1),
        });

        Assert.Same(body, Versioner(enabled: shape != "disabled").Rewrite(body));
    }

    // Where only computation leads to the loop, a failed test returns the method's twin's result for its arguments in
    // place of the jump into the original loop; every argument is pushed, so the stack has room for them.
    [Fact]
    public void AFailedTestCallsTheMethodsTwinWhereNothingRanBefore()
    {
        var instance = new MethodInstanceModel(Owner, CliTypeIdentity.Named(Assembly, "Test", "Owner", false), [], Owner.Signature);
        var body = Body(Loop(step: 1)) with { MaxStack = 0, MethodInstance = instance };
        var twin = LoopTwins.Of(instance);

        var versioned = Versioner(fallback: new LoopTwinVersionFallback(new EffectFreeEntryPaths(
            new NetWasm.Compiler.ControlFlow.ControlFlowGraphBuilderFactory().Create(), new Intrinsics()), new NothingHeld())).Rewrite(body);

        var call = Assert.Single(versioned.Instructions, instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } && method == twin);
        var index = CilInstructionIndex.Of(versioned.Instructions, call);
        Assert.Equal([CilOperation.LoadArgument, CilOperation.LoadArgument, CilOperation.Call, CilOperation.Return],
            versioned.Instructions[(index - 2)..(index + 2)].Select(static instruction => instruction.Operation));
        Assert.True(versioned.MaxStack >= 2);
    }

    private sealed class NothingHeld : IHeldValueCounter
    {
        public int? Count(CilMethodBody body, int index) => 0;
    }

    // A loop twin is the method without the copies: the versioners leave it as it is.
    [Fact]
    public void TheVersionersLeaveALoopTwinAsItIs()
    {
        var instance = new MethodInstanceModel(Owner, CliTypeIdentity.Named(Assembly, "Test", "Owner", false), [], Owner.Signature);
        var twin = LoopTwins.Of(instance);
        var body = Body(Loop(step: 1)) with { Method = twin.Definition, MethodInstance = twin };

        Assert.Same(body, new ByRefLoopVersioners(Versioner()).Rewrite(body));
        Assert.NotSame(body, new ByRefLoopVersioners(Versioner()).Rewrite(Body(Loop(step: 1))));
    }

    // A read at a constant index, pushed or stored once in the loop to a local, reads one element wherever the counter
    // is: the copy marks it too, and the tests check that one element is not at 0. A loop that reads only fixed elements
    // keeps its checks; a constant local a branch could bypass is no constant.
    [Theory]
    [InlineData("pushed", 2)]
    [InlineData("local", 2)]
    [InlineData("bypassed local", 1)]
    [InlineData("only fixed", 0)]
    public void AReadAtAConstantIndexIsMarkedWithTheCountersReads(string shape, int marks)
    {
        var code = new CilBuilder()
            .Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Branch(CilOperation.Branch, "condition")
            .Label("head");
        if (shape == "bypassed local") code.Local(CilOperation.LoadArgument, 1).Branch(CilOperation.BranchIfTrue, "read");
        code.Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreLocal, 2).Label("read");
        if (shape != "only fixed")
        {
            code.Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0)
                .Op(CilOperation.Call, new CilOperand.MethodInstance(Add)).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32))
                .Op(CilOperation.BitwiseXor).Local(CilOperation.StoreLocal, 1);
        }
        code.Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadArgument, 0);
        if (shape == "pushed") code.Op(CilOperation.LoadInt32, 5);
        else code.Local(CilOperation.LoadLocal, 2);
        var body = new CilMethodBody(Owner, 4, [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4], code
            .Op(CilOperation.Call, new CilOperand.MethodInstance(Add)).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32))
            .Op(CilOperation.BitwiseXor).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Label("condition").Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadArgument, 1)
            .Branch(CilOperation.BranchIfLessThanSigned, "head")
            .Local(CilOperation.LoadLocal, 1).Return().Build())
        { LocalSignatureTypes = [Int32, Int32, Int32] };

        var versioned = Versioner().Rewrite(body);

        Assert.Equal(marks, versioned.Instructions.Count(static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } && method == NonZero));
        if (marks == 0) Assert.Same(body, versioned);
    }

    // A bound is constants and variables the loop leaves alone, added, subtracted and converted: one read through an
    // address, a product, or an add short of an operand is none, and the loop keeps its checks.
    [Theory]
    [InlineData("an argument's address")]
    [InlineData("a local's address")]
    [InlineData("a product")]
    [InlineData("the counter plus one")]
    public void ABoundItCannotProveFixedKeepsTheLoop(string bound)
    {
        var code = new CilBuilder()
            .Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Branch(CilOperation.Branch, "condition")
            .Label("head");
        Xor(code, 0);
        code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Label("condition").Local(CilOperation.LoadLocal, 0);
        _ = bound switch
        {
            "an argument's address" => code.Local(CilOperation.LoadArgumentAddress, 1).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)),
            "a local's address" => code.Local(CilOperation.LoadLocalAddress, 2).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)),
            "a product" => code.Local(CilOperation.LoadArgument, 1).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Multiply),
            _ => code.Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.LoadArgument, 1),
        };
        var body = new CilMethodBody(Owner, 4, [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4],
            code.Branch(CilOperation.BranchIfLessThanSigned, "head").Local(CilOperation.LoadLocal, 1).Return().Build())
        {
            LocalSignatureTypes = [Int32, Int32, Int32],
        };

        Assert.Same(body, Versioner().Rewrite(body));
    }

    // `while (bound - i >= 1)`: the count left is the one bound no reader has checked to stand alone, so the versioner
    // does: one whose add or conversion would take a value from below the condition keeps the loop.
    [Theory]
    [InlineData("an argument", true)]
    [InlineData("an add short of an operand", false)]
    [InlineData("a conversion of nothing", false)]
    public void ARemainingCountIsTestedOnlyWhereItsBoundStandsAlone(string bound, bool tested)
    {
        var code = new CilBuilder()
            .Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Branch(CilOperation.Branch, "condition")
            .Label("head");
        Xor(code, 0);
        code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Label("condition");
        _ = bound switch
        {
            "an add short of an operand" => code.Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add),
            "a conversion of nothing" => code.Op(CilOperation.ConvertInt32).Local(CilOperation.LoadArgument, 1),
            _ => code.Local(CilOperation.LoadArgument, 1),
        };
        var body = new CilMethodBody(Owner, 4, [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4],
            code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.Subtract).Op(CilOperation.LoadInt32, 1)
                .Branch(CilOperation.BranchIfGreaterThanOrEqualSigned, "head").Local(CilOperation.LoadLocal, 1).Return().Build())
        {
            LocalSignatureTypes = [Int32, Int32, Int32],
        };

        Assert.Equal(tested, !ReferenceEquals(body, Versioner().Rewrite(body)));
    }

    // A loop holding loops is versioned where a failed test runs the twin: each loop it holds whose counter starts at a
    // constant and whose range and references the outer loop leaves alone is tested ahead of the nest with it, so the
    // nest's copy marks every read and the loops held are not versioned on their own; a loop held in turn rides along
    // too, and a counted-down loop's range loads its counter, which is that constant. Without the twin, or where a loop
    // held cannot ride along, only the loops held that are versioned on their own mark their reads.
    [Theory]
    [InlineData("a nest", true, 2)]
    [InlineData("a nest", false, 1)]
    [InlineData("a nest three deep", true, 3)]
    [InlineData("an inner bound set before the nest", true, 2)]
    [InlineData("a counted-down inner loop", true, 2)]
    [InlineData("an inner loop stepping by two", true, 2)]
    [InlineData("a loop before the nest", true, 3)]
    [InlineData("an inner loop without reads", true, 1)]
    [InlineData("an inner bound the outer writes", true, 1)]
    [InlineData("an inner counter the outer sets", true, 1)]
    [InlineData("a second way into the inner loop", true, 1)]
    [InlineData("an inner loop after the update", true, 1)]
    public void ALoopNestIsTestedAheadWhereATwinRunsInItsPlace(string shape, bool twin, int marks)
    {
        var instance = new MethodInstanceModel(Owner, CliTypeIdentity.Named(Assembly, "Test", "Owner", false), [], Owner.Signature);
        var body = new CilMethodBody(Owner, 4, [.. Enumerable.Repeat(CliValueKind.I4, 5)], Nest(shape))
        {
            LocalSignatureTypes = [.. Enumerable.Repeat(Int32, 5)],
            MethodInstance = instance,
        };
        var fallback = twin
            ? new LoopTwinVersionFallback(new EffectFreeEntryPaths(new NetWasm.Compiler.ControlFlow.ControlFlowGraphBuilderFactory().Create(),
                new Intrinsics()), new HeldValueCounter(LocalValues.LocalValueFixtures.Graphs, LocalValues.LocalValueFixtures.Stacks))
            : (ILoopVersionFallback)InFunctionLoopVersionFallback.Instance;

        var versioned = Versioner(fallback: fallback).Rewrite(body);

        Assert.Equal(marks, versioned.Instructions.Count(static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } && method == NonZero));
    }

    [Fact]
    public void ItRejectsMissingCollaboratorsAndBodies()
    {
        Assert.Throws<ArgumentNullException>(() => Versioner().Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() => ByRefLoopVersionerFactory.Create(null!, new Methods(), Readers(), InFunctionLoopVersionFallback.Instance, true));
        Assert.Throws<ArgumentNullException>(() => ByRefLoopVersionerFactory.Create(new Intrinsics(), null!, Readers(), InFunctionLoopVersionFallback.Instance, true));
        Assert.Throws<ArgumentNullException>(() => ByRefLoopVersionerFactory.Create(new Intrinsics(), new Methods(), null!,
            InFunctionLoopVersionFallback.Instance, true));
        Assert.Throws<ArgumentNullException>(() => ByRefLoopVersionerFactory.Create(new Intrinsics(), new Methods(), Readers(), null!, true));
    }

    // i in local 0, sum in local 1; first is argument 0 and count argument 1.
    private static ImmutableArray<CilInstruction> Loop(int step, bool intoBody = false, bool innerBack = false)
    {
        var code = new CilBuilder()
            .Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0);
        if (intoBody) code.Local(CilOperation.LoadArgument, 1).Branch(CilOperation.BranchIfTrue, "read");
        code.Branch(CilOperation.Branch, "condition")
            .Label("head").Op(CilOperation.Nop)
            .Label("read")
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(Add)).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32))
            .Op(CilOperation.BitwiseXor).Local(CilOperation.StoreLocal, 1);
        if (innerBack) code.Local(CilOperation.LoadLocal, 1).Branch(CilOperation.BranchIfFalse, "read");
        return code
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, step).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Label("condition").Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadArgument, 1)
            .Branch(CilOperation.BranchIfLessThanSigned, "head")
            .Local(CilOperation.LoadLocal, 1).Return().Build();
    }

    // i in local 0, sum in local 1, the inner loop's j in local 2, a bound in local 3 and the innermost loop's counter in
    // local 4; first is argument 0 and count argument 1. Each loop xors element first[counter] into the sum.
    private static ImmutableArray<CilInstruction> Nest(string shape)
    {
        var code = new CilBuilder();
        if (shape == "a loop before the nest") Counted(code, 0, "before");
        if (shape == "an inner bound set before the nest") code.Local(CilOperation.LoadArgument, 1).Local(CilOperation.StoreLocal, 3);
        code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Branch(CilOperation.Branch, "condition")
            .Label("head");
        if (shape == "an inner bound the outer writes") code.Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 3);
        if (shape == "a second way into the inner loop") code.Local(CilOperation.LoadArgument, 1).Branch(CilOperation.BranchIfTrue, "inner condition");
        if (shape != "an inner loop after the update") Inner(code, shape);
        Xor(code, 0);
        code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0);
        if (shape == "an inner loop after the update") Inner(code, shape);
        return code
            .Label("condition").Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadArgument, 1)
            .Branch(CilOperation.BranchIfLessThanSigned, "head")
            .Local(CilOperation.LoadLocal, 1).Return().Build();

        static void Inner(CilBuilder code, string shape)
        {
            if (shape == "a counted-down inner loop")
            {
                code.Op(CilOperation.LoadInt32, 3).Local(CilOperation.StoreLocal, 2)
                    .Branch(CilOperation.Branch, "inner condition")
                    .Label("inner head")
                    .Local(CilOperation.LoadLocal, 2).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Subtract).Local(CilOperation.StoreLocal, 2);
                Xor(code, 2);
                code.Label("inner condition").Local(CilOperation.LoadLocal, 2).Op(CilOperation.LoadInt32, 1)
                    .Branch(CilOperation.BranchIfGreaterThanOrEqualSigned, "inner head");
                return;
            }
            if (shape == "an inner counter the outer sets") code.Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 2);
            else code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 2);
            code.Branch(CilOperation.Branch, "inner condition").Label("inner head");
            if (shape == "an inner loop without reads") code.Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 3).Op(CilOperation.Multiply).Local(CilOperation.StoreLocal, 1);
            else Xor(code, 2);
            if (shape == "a nest three deep") Counted(code, 4, "innermost");
            code.Local(CilOperation.LoadLocal, 2).Op(CilOperation.LoadInt32, shape == "an inner loop stepping by two" ? 2 : 1)
                .Op(CilOperation.Add).Local(CilOperation.StoreLocal, 2)
                .Label("inner condition").Local(CilOperation.LoadLocal, 2)
                .Local(shape is "an inner bound the outer writes" or "an inner bound set before the nest" ? CilOperation.LoadLocal : CilOperation.LoadArgument,
                    shape is "an inner bound the outer writes" or "an inner bound set before the nest" ? 3 : 1)
                .Branch(CilOperation.BranchIfLessThanSigned, "inner head");
        }
    }

    // `for (counter = 0; counter < count; counter++)`, its body xoring first[counter] into the sum.
    private static void Counted(CilBuilder code, int counter, string name)
    {
        code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, counter)
            .Branch(CilOperation.Branch, $"{name} condition")
            .Label($"{name} head");
        Xor(code, counter);
        code.Local(CilOperation.LoadLocal, counter).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, counter)
            .Label($"{name} condition").Local(CilOperation.LoadLocal, counter).Local(CilOperation.LoadArgument, 1)
            .Branch(CilOperation.BranchIfLessThanSigned, $"{name} head");
    }

    private static void Xor(CilBuilder code, int counter) =>
        code.Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, counter)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(Add)).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32))
            .Op(CilOperation.BitwiseXor).Local(CilOperation.StoreLocal, 1);

    private static CilMethodBody Body(ImmutableArray<CilInstruction> code) =>
        new(Owner, 4, [CliValueKind.I4, CliValueKind.I4], code) { LocalSignatureTypes = [Int32, Int32] };

    private static IByRefLoopVersioner Versioner(bool enabled = true, ILoopVersionFallback? fallback = null) =>
        ByRefLoopVersionerFactory.Create(new Intrinsics(), new Methods(), Readers(), fallback ?? InFunctionLoopVersionFallback.Instance, enabled);

    private static ByRefLoopConditionReaders Readers() =>
        new(new BoundedCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()), new RemainingCountConditionReader(CounterUpdateReaderFactory.Rising()), new FallingCounterConditionReader(CounterUpdateReaderFactory.FallingFirst()));

    private static MethodInstanceModel Method(
        int token, string name, CliTypeIdentity returns, CliTypeIdentity[] parameters, CliTypeIdentity[] arguments)
    {
        var signature = new MethodSignatureModel(returns, [.. parameters]);
        var definition = new MethodDefinitionModel(new(Assembly, token), new(Assembly, 0x02000002), name, true, signature, 1);
        return new(definition, CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "Unsafe", isValueType: false),
            [.. arguments], signature);
    }

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method.MetadataToken == 0x06000001 ? RuntimeIntrinsic.UnsafeAdd : default;
            return method.MetadataToken == 0x06000001;
        }
    }

    private sealed class Methods : IVectorLoopMethodResolver
    {
        public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane) => NonZero;
    }
}
