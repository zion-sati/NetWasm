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
            new NetWasm.Compiler.ControlFlow.ControlFlowGraphBuilderFactory().Create(), new Intrinsics()))).Rewrite(body);

        var call = Assert.Single(versioned.Instructions, instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } && method == twin);
        var index = CilInstructionIndex.Of(versioned.Instructions, call);
        Assert.Equal([CilOperation.LoadArgument, CilOperation.LoadArgument, CilOperation.Call, CilOperation.Return],
            versioned.Instructions[(index - 2)..(index + 2)].Select(static instruction => instruction.Operation));
        Assert.True(versioned.MaxStack >= 2);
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

    [Fact]
    public void ItRejectsMissingCollaboratorsAndBodies()
    {
        Assert.Throws<ArgumentNullException>(() => Versioner().Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() => new ByRefLoopVersioner(null!, new Methods(), Readers(), InFunctionLoopVersionFallback.Instance, true));
        Assert.Throws<ArgumentNullException>(() => new ByRefLoopVersioner(new Intrinsics(), null!, Readers(), InFunctionLoopVersionFallback.Instance, true));
        Assert.Throws<ArgumentNullException>(() => new ByRefLoopVersioner(new Intrinsics(), new Methods(), null!,
            InFunctionLoopVersionFallback.Instance, true));
        Assert.Throws<ArgumentNullException>(() => new ByRefLoopVersioner(new Intrinsics(), new Methods(), Readers(), null!, true));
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

    private static CilMethodBody Body(ImmutableArray<CilInstruction> code) =>
        new(Owner, 4, [CliValueKind.I4, CliValueKind.I4], code) { LocalSignatureTypes = [Int32, Int32] };

    private static ByRefLoopVersioner Versioner(bool enabled = true, ILoopVersionFallback? fallback = null) =>
        new(new Intrinsics(), new Methods(), Readers(), fallback ?? InFunctionLoopVersionFallback.Instance, enabled);

    private static ByRefLoopConditionReaders Readers() =>
        new(new BoundedCounterConditionReader(), new RemainingCountConditionReader(), new FallingCounterConditionReader());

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
