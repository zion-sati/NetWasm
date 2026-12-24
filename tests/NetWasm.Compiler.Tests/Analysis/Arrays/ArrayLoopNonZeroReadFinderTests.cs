// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// The element reads right behind a bounds check, whose addresses one test of the whole run proves not 0.
public sealed class ArrayLoopNonZeroReadFinderTests
{
    private const int X = 0, Length = 1, Reference = 2, OtherLength = 3, Number = 4;
    private const int Check = 2, Read = 8, SecondCheck = 12, SecondRead = 18;
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Long = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly MethodInstanceModel UnsafeAdd = Add(1, CliValueKind.NativeInt, Int);

    [Fact]
    public void EachReadBehindItsCheckIsInARun()
    {
        var found = Find(Code(), new() { [SecondCheck] = new(1, OtherLength, 15), [Check] = new(0, Length, 5) });

        Assert.Equal([new(Reference, Length, Int), new(Reference, OtherLength, Long)], found.Runs);
        Assert.Equal([(Read, Int), (SecondRead, Long)], found.Reads.OrderBy(static read => read.Key).Select(static read => (read.Key, read.Value)));
    }

    [Fact]
    public void NoReadIsNone() => Assert.Same(ArrayLoopNonZeroReads.None, Find(Code(), []));

    // Each change to the check or the read breaks one condition.
    [Theory]
    [InlineData(0, CilOperation.Nop, null)]
    [InlineData(0, CilOperation.LoadArgument, X)]
    [InlineData(1, CilOperation.LoadArgument, Length)]
    [InlineData(1, CilOperation.LoadLocal, OtherLength)]
    [InlineData(5, CilOperation.LoadArgument, Reference)]
    [InlineData(5, CilOperation.LoadLocal, Number)]
    [InlineData(6, CilOperation.LoadArgument, X)]
    [InlineData(6, CilOperation.LoadLocal, Length)]
    [InlineData(6, CilOperation.Return, null)]
    [InlineData(7, CilOperation.ConvertInt64, null)]
    [InlineData(8, CilOperation.CallVirtual, null)]
    [InlineData(8, CilOperation.Call, null)]
    public void AnyOtherShapeHasNoRead(int index, CilOperation operation, int? operand)
    {
        var code = Code();
        code[index] = Instruction(index, operation, operand is { } value ? new CilOperand.Index(value) : null);

        AssertNone(code);
    }

    [Fact]
    public void AnyOtherCallHasNoRead()
    {
        AssertNone(Reading(Add(7, CliValueKind.NativeInt, Int)));
        AssertNone(Reading(Add(3, CliValueKind.NativeInt, Int)));
        AssertNone(Reading(Add(1, CliValueKind.I4, Int)));
        AssertNone(Reading(Add(1, CliValueKind.NativeInt)));
        AssertNone(Code(), resolves: false);
    }

    // The read's block must be the loop's and entered from the check alone, and the reference the loop's to keep.
    [Fact]
    public void AReadReachedAnyOtherWayHasNoRun()
    {
        AssertNone(Code(), loop: [0]);
        AssertNone(Code(), invariant: false);
        Assert.Same(ArrayLoopNonZeroReads.None, Find(Code(), new() { [Check - 1] = new(0, Length, 5) }));
        var joined = Code();
        joined[3] = Instruction(3, CilOperation.Nop);
        joined[4] = Instruction(4, CilOperation.Branch, new CilOperand.BranchTarget(5));
        AssertNone(joined);
        joined[2] = Instruction(2, CilOperation.BranchIfLessThanUnsigned, new CilOperand.BranchTarget(9));
        AssertNone(joined);
    }

    [Theory]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, 9)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 9)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 3)]
    public void ACheckPassesWhereItsIndexIsInRange(CilOperation operation, int passing) =>
        Assert.Equal(new(1, Length, passing), ArrayLoopCheck.Of(1, Length, Instruction(2, operation, new CilOperand.BranchTarget(9))));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void RejectsMissingInput(int missing) => Assert.Throws<ArgumentNullException>(() => Finder().Find(
        missing == 0 ? null! : Flow(Code()), missing == 1 ? null! : Loop([0]),
        missing == 2 ? null! : new Dictionary<int, ArrayLoopCheck>(), missing == 3 ? null! : static _ => true));

    private static void AssertNone(CilInstruction[] code, int[]? loop = null, bool invariant = true, bool resolves = true) =>
        Assert.Same(ArrayLoopNonZeroReads.None, Find(code, new() { [Check] = new(0, Length, 5) }, loop, invariant, resolves));

    private static ArrayLoopNonZeroReads Find(
        CilInstruction[] code, Dictionary<int, ArrayLoopCheck> checks, int[]? loop = null, bool invariant = true, bool resolves = true)
    {
        var flow = Flow(code);
        // The second check's block is the first read's.
        var placed = checks.ToDictionary(static check => check.Key,
            check => check.Value with { Block = flow.Graph.GetBlockAtOffset(check.Key == SecondCheck ? 5 : 0).Index });
        return Finder(resolves).Find(flow, Loop(loop ?? [.. flow.Graph.Blocks.Select(static block => block.Index)]), placed,
            local => invariant && local == Reference);
    }

    private static ArrayLoopNonZeroReadFinder Finder(bool resolves = true)
    {
        var facts = new MethodFacts();
        facts.Intrinsics[UnsafeAdd.Definition.Key] = RuntimeIntrinsic.UnsafeAdd;
        facts.Intrinsics[Add(3, CliValueKind.NativeInt).Definition.Key] = RuntimeIntrinsic.StringLength;
        return new(resolves ? facts : new Unresolved(), facts);
    }

    private static ArrayLoopInduction Loop(int[] blocks) => new(X, -1, 0, 0, 0, [.. blocks]);

    // if ((uint)x >= (uint)length) throw; Unsafe.Add(ref reference, (nuint)x); and the same against another length.
    private static CilInstruction[] Code() =>
    [
        .. Section(0, Length, CilOperation.ConvertNativeUInt, UnsafeAdd), .. Section(10, OtherLength, CilOperation.ConvertNativeInt, Add(1, CliValueKind.NativeInt, Long)),
        Instruction(20, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Instruction(21, CilOperation.Return),
    ];

    private static CilInstruction[] Reading(MethodInstanceModel add)
    {
        var code = Code();
        code[Read] = Instruction(Read, CilOperation.Call, new CilOperand.MethodInstance(add));
        return code;
    }

    private static CilInstruction[] Section(int at, int length, CilOperation conversion, MethodInstanceModel add) =>
    [
        Instruction(at, CilOperation.LoadLocal, new CilOperand.Index(X)),
        Instruction(at + 1, CilOperation.LoadLocal, new CilOperand.Index(length)),
        Instruction(at + 2, CilOperation.BranchIfLessThanUnsigned, new CilOperand.BranchTarget(at + 5)),
        Instruction(at + 3, CilOperation.LoadNull),
        Instruction(at + 4, CilOperation.Throw),
        Instruction(at + 5, CilOperation.LoadLocal, new CilOperand.Index(Reference)),
        Instruction(at + 6, CilOperation.LoadLocal, new CilOperand.Index(X)),
        Instruction(at + 7, conversion),
        Instruction(at + 8, CilOperation.Call, new CilOperand.MethodInstance(add)),
        Instruction(at + 9, CilOperation.Pop),
    ];

    private static MethodInstanceModel Add(int token, CliValueKind offset, params CliTypeIdentity[] arguments)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedAddress, CliValueKind.ManagedAddress, offset);
        return Method(token) with { Definition = Method(token).Definition with { Signature = signature }, Signature = signature, MethodArguments = [.. arguments] };
    }

    private static ValidatedControlFlowGraph Flow(CilInstruction[] code) => new(
        new ControlFlowGraphBuilderFactory().Create().Build(Body(code) with
        {
            Locals = [CliValueKind.I4, CliValueKind.I4, CliValueKind.ManagedAddress, CliValueKind.I4, CliValueKind.I4],
        }),
        ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);

    private sealed class Unresolved : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
