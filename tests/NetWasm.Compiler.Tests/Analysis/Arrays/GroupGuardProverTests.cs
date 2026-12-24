// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// A group guard's subtraction is proven where the ranges of its operands keep the difference within int, and not where they
// allow it past either end or are not known.
public sealed class GroupGuardProverTests
{
    [Fact]
    public void RejectsMissingInput()
    {
        var flow = Flow(new IntegerCode().Arg(0).Ld(3).Op(CilOperation.Subtract).Op(CilOperation.Return));
        Assert.Throws<ArgumentNullException>(() => new GroupGuardProver(null!));
        Assert.Throws<ArgumentNullException>(() => new GroupGuardProver(Ranges()).Prove(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => new GroupGuardProver(Ranges()).Prove(flow, null!));
    }

    [Theory]
    [InlineData(int.MinValue, 0, true)]
    [InlineData(int.MinValue + 3, 3, true)]
    [InlineData(int.MinValue + 2, 3, false)]
    [InlineData(int.MinValue, 1, false)]
    [InlineData(int.MaxValue, 3, true)]
    [InlineData(int.MaxValue - 1, -1, true)]
    [InlineData(int.MaxValue, -1, false)]
    public void AConstantBoundIsProvenWhereTheDifferenceIsAnInt(int bound, int taken, bool proven)
    {
        var flow = Flow(new IntegerCode().Ld(bound).Ld(taken).Op(CilOperation.Subtract).Op(CilOperation.Return));

        Assert.Equal(proven ? [2] : [], new GroupGuardProver(Ranges()).Prove(flow, new HashSet<int> { 2 }));
    }

    // `bound - 3` past `if (bound < least) goto out`, and with no test at all.
    [Theory]
    [InlineData(0, true)]
    [InlineData(int.MinValue + 3, true)]
    [InlineData(int.MinValue + 2, false)]
    [InlineData(null, false)]
    public void ABoundTestedFirstIsProven(int? least, bool proven)
    {
        var code = new IntegerCode().Arg(0).Store(0);
        if (least is { } value) code.Load(0).Ld(value).Go(CilOperation.BranchIfLessThanSigned, "out");
        code.Load(0).Ld(3).Label("subtract").Op(CilOperation.Subtract).Op(CilOperation.Return)
            .Label("out").Ld(0).Op(CilOperation.Return);
        var subtraction = code["subtract"];

        Assert.Equal(proven ? [subtraction] : [],
            new GroupGuardProver(Ranges()).Prove(Flow(code), new HashSet<int> { subtraction }));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AnOperandOfUnknownRangeIsNotProven(bool bound, bool taken)
    {
        var flow = Flow(new IntegerCode().Ld(9).Ld(3).Op(CilOperation.Subtract).Op(CilOperation.Return));
        var stack = ImmutableArray.Create<IntegerRange?>(bound ? new(9, 9) : null, taken ? new(3, 3) : null);

        Assert.Empty(new GroupGuardProver(new Fixed(new() { [2] = stack })).Prove(flow, new HashSet<int> { 2 }));
        Assert.Empty(new GroupGuardProver(new Fixed([])).Prove(flow, new HashSet<int> { 2 }));
    }

    private static IntegerRangeAnalysis Ranges() =>
        IntegerRangeAnalysisFactory.Create(new StackEffectResolver(new Calls()), NoDeclaredValueRanges.Instance);

    private static ValidatedControlFlowGraph Flow(IntegerCode code)
    {
        var program = new IntegerCode.EmptyProgram();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program)
            .Validate(new ControlFlowGraphBuilderFactory().Create().Build(code.Body([CliValueKind.I4])));
    }

    private sealed class Fixed(Dictionary<int, ImmutableArray<IntegerRange?>> stacks) : IIntegerRangeAnalysis
    {
        public IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>> StacksAt(
            ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> offsets) => stacks;
    }

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
