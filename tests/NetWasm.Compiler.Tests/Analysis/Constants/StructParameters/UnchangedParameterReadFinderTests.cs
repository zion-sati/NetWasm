// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.Analysis.Constants.StructParameters;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

namespace NetWasm.Compiler.Tests.Analysis.Constants.StructParameters;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

// In these bodies an ldarga before a ldfld reads the argument; one before a pop may change it then or later.
public sealed class UnchangedParameterReadFinderTests
{
    [Fact]
    public void EveryReadOfAnArgumentNothingChangesReadsWhatTheCallerPassed()
    {
        Assert.Equal([0, 3], Find(Read(0), Read(3), [Instruction(6, CilOperation.Return)]));
        Assert.Empty(Find([Instruction(0, CilOperation.Return)]));
    }

    [Fact]
    public void OnlyTheReadsBeforeAChangeInItsBlockDo()
    {
        Assert.Equal([0], Find(Read(0), Exposed(3), Read(5), [Instruction(8, CilOperation.Return)]));
        Assert.Equal([0], Find(Read(0), [Constant(3, 1), At(4, CilOperation.StoreArgument, 0)], Read(5), [Instruction(8, CilOperation.Return)]));
    }

    // if (format._symbol != 0) format.Format(); return format._symbol;
    [Fact]
    public void AReadAfterABranchThatMayHaveChangedItDoesNot() =>
        Assert.Equal([0], Find([.. Read(0).Take(2), Branch(2, CilOperation.BranchIfFalse, 5)], Exposed(3), Read(5), [Instruction(8, CilOperation.Return)]));

    // The arm that does not change it still reads what the caller passed.
    [Fact]
    public void AReadOnTheOtherSideOfABranchDoes() =>
        Assert.Equal([0, 6], Find([.. Read(0).Take(2), Branch(2, CilOperation.BranchIfFalse, 6)], Exposed(3),
            [Instruction(5, CilOperation.Return)], Read(6), [Instruction(9, CilOperation.Return)]));

    // A loop runs the read again after the change that follows it.
    [Fact]
    public void AReadALoopRunsAgainAfterAChangeDoesNot() =>
        Assert.Empty(Find(Read(0), Exposed(3), [Constant(5, 1), Branch(6, CilOperation.BranchIfTrue, 0), Instruction(7, CilOperation.Return)]));

    // The division after the change may throw into the handler.
    [Fact]
    public void AReadInAHandlerOfAChangeDoesNot()
    {
        var method = Static(1, CliValueKind.ValueType);
        ImmutableArray<CilInstruction> instructions =
        [
            .. Exposed(0), Constant(2, 1), Constant(3, 0), Instruction(4, CilOperation.Divide), Instruction(5, CilOperation.Pop),
            Branch(6, CilOperation.Leave, 12),
            Instruction(7, CilOperation.Pop), .. Read(8), Branch(11, CilOperation.Leave, 12),
            Instruction(12, CilOperation.Return),
        ];
        var body = new CilMethodBody(method.Definition, 8, [], instructions)
        {
            MethodInstance = method,
            ExceptionRegions = [new(CilExceptionRegionKind.Catch, 0, 7, 7, 5, TypeKey, null)],
        };

        Assert.Empty(new UnchangedParameterReadFinder(new FieldLoads()).Find(Built(method, body), 0));
    }

    [Fact]
    public void AMethodWithAFilterKeepsItsReadsOnceSomethingChangesTheArgument()
    {
        var method = Static(1, CliValueKind.ValueType);
        ImmutableArray<CilInstruction> instructions =
        [
            .. Read(0), .. Exposed(3), Branch(5, CilOperation.Leave, 11),
            Instruction(6, CilOperation.Pop), Constant(7, 1), Instruction(8, CilOperation.EndFilter),
            Instruction(9, CilOperation.Pop), Branch(10, CilOperation.Leave, 11),
            Instruction(11, CilOperation.Return),
        ];
        var body = new CilMethodBody(method.Definition, 8, [], instructions)
        {
            MethodInstance = method,
            ExceptionRegions = [new(CilExceptionRegionKind.Filter, 0, 6, 9, 2, null, 6)],
        };

        Assert.Empty(new UnchangedParameterReadFinder(new FieldLoads()).Find(Built(method, body), 0));
    }

    [Fact]
    public void AnotherArgumentsChangesDoNotMatter()
    {
        var body = Bodied(Static(1, CliValueKind.ValueType, CliValueKind.ValueType), [At(0, CilOperation.LoadArgumentAddress, 1),
            Instruction(1, CilOperation.Pop), .. Read(2), At(5, CilOperation.LoadArgument, 0), Instruction(6, CilOperation.Return)]);

        Assert.Equal([2], new UnchangedParameterReadFinder(new FieldLoads()).Find(body, 0));
    }

    [Fact]
    public void NeedsItsReaderAndABody()
    {
        Assert.Throws<ArgumentNullException>(() => new UnchangedParameterReadFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new UnchangedParameterReadFinder(new FieldLoads()).Find(null!, 0));
    }

    private static ImmutableArray<int> Find(params CilInstruction[][] parts) =>
        new UnchangedParameterReadFinder(new FieldLoads()).Find(Bodied(Static(1, CliValueKind.ValueType), [.. parts.SelectMany(static part => part)]), 0);

    // ldarga.0; ldfld; pop
    private static CilInstruction[] Read(int offset) =>
        [At(offset, CilOperation.LoadArgumentAddress, 0), Instruction(offset + 1, CilOperation.LoadField), Instruction(offset + 2, CilOperation.Pop)];

    // ldarga.0; pop
    private static CilInstruction[] Exposed(int offset) =>
        [At(offset, CilOperation.LoadArgumentAddress, 0), Instruction(offset + 1, CilOperation.Pop)];

    private sealed class FieldLoads : IParameterAddressReadDecider
    {
        public bool ReadsOnly(ImmutableArray<CilInstruction> instructions, int position) =>
            instructions[position + 1].Operation == CilOperation.LoadField;
    }
}
