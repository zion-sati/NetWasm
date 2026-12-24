// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Quotients;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Quotients;

public sealed class QuotientCandidateReaderTests
{
    [Fact]
    public void ReadsTheOperationsOnPushedOperands()
    {
        var found = Read(QuotientBodies.Body([.. QuotientBodies.Apply(CilOperation.Divide), .. QuotientBodies.Apply(CilOperation.Remainder),
            .. QuotientBodies.Apply(CilOperation.DivideUnsigned), .. QuotientBodies.Apply(CilOperation.RemainderUnsigned), QuotientBodies.Return]));

        var unsigned = QuotientBodies.Signed with { Unsigned = true };
        Assert.Equal([2, 10], found.Divisions.Keys);
        Assert.Equal([new(QuotientBodies.Signed, CliValueKind.I4), new(unsigned, CliValueKind.I4)], found.Divisions.Values);
        Assert.Equal([6, 14], found.Remainders.Keys);
        Assert.Equal([QuotientBodies.Signed, unsigned], found.Remainders.Values);
    }

    [Fact]
    public void AnOperandIsASlotOrAConstant()
    {
        var argument = Divisor((CilOperation.LoadArgument, new CilOperand.Index(1)))!.Value;
        Assert.Equal((CilOperation.LoadArgument, 1), (argument.Operation, argument.Value));
        Assert.Equal(new QuotientOperand(CilOperation.LoadInt32, 3), Divisor((CilOperation.LoadInt32, new CilOperand.ConstantI4(3))));
        Assert.Equal(new QuotientOperand(CilOperation.LoadInt64, 3), Divisor((CilOperation.LoadInt64, new CilOperand.ConstantI8(3))));
        Assert.Null(Divisor((CilOperation.LoadNull, null)));
        Assert.Empty(Read(QuotientBodies.Body((CilOperation.LoadNull, null), QuotientBodies.Load(1), (CilOperation.Divide, null),
            (CilOperation.Pop, null), QuotientBodies.Return)).Divisions);
    }

    [Fact]
    public void OnlyIntegersOfOneSizeTakePart()
    {
        var body = QuotientBodies.Body([.. QuotientBodies.Apply(CilOperation.Divide), QuotientBodies.Return]);
        foreach (var kind in new[] { CliValueKind.I4, CliValueKind.I8, CliValueKind.NativeInt })
        {
            Assert.Equal(kind, Assert.Single(Read(body, [kind, kind]).Divisions).Value.Kind);
        }
        Assert.Empty(Read(body, [CliValueKind.F8, CliValueKind.F8]).Divisions);
        Assert.Empty(Read(body, [CliValueKind.NativeInt, CliValueKind.I4]).Divisions);
        Assert.Empty(new QuotientCandidateReader().Read(QuotientBodies.Validated(body, reached: false)).Divisions);
    }

    // A branch to the operation or to its divisor brings an operand of another path.
    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 0)]
    [InlineData(2, 1)]
    public void AnOperandAnotherPathMayPushDoesNot(int target, int found) => Assert.Equal(found, Read(QuotientBodies.Body(
        QuotientBodies.Load(0), QuotientBodies.Branch(CilOperation.BranchIfTrue, target),
        QuotientBodies.Load(0), QuotientBodies.Load(1), (CilOperation.Divide, null), (CilOperation.Pop, null), QuotientBodies.Return)).Divisions.Count);

    [Fact]
    public void ASlotWhoseAddressIsTakenDoesNot()
    {
        Assert.Empty(Read(QuotientBodies.Body([(CilOperation.LoadLocalAddress, new CilOperand.Index(1)), (CilOperation.Pop, null),
            .. QuotientBodies.Apply(CilOperation.Divide), QuotientBodies.Return])).Divisions);
        Assert.Empty(Read(QuotientBodies.Body((CilOperation.LoadArgumentAddress, new CilOperand.Index(2)), (CilOperation.Pop, null),
            (CilOperation.LoadArgument, new CilOperand.Index(2)), QuotientBodies.Load(1), (CilOperation.Divide, null), (CilOperation.Pop, null),
            QuotientBodies.Return)).Divisions);
    }

    // A store before the handler leaves the slot in; one in the handler or its filter takes it out.
    [Fact]
    public void ASlotAHandlerStoresDoesNot()
    {
        var local = QuotientBodies.Store(0);
        (CilOperation, CilOperand?)[] argument = [local[0], (CilOperation.StoreArgument, new CilOperand.Index(2))];
        Assert.Single(Read(Guarded(local, QuotientBodies.Store(5), QuotientBodies.Load(0))).Divisions);
        Assert.Empty(Read(Guarded(QuotientBodies.Store(5), local, QuotientBodies.Load(0))).Divisions);
        Assert.Empty(Read(Guarded(QuotientBodies.Store(5), argument, (CilOperation.LoadArgument, new CilOperand.Index(2)))).Divisions);

        var filtered = QuotientBodies.Body([QuotientBodies.Branch(CilOperation.Leave, 7),
            (CilOperation.Pop, null), .. local, (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.EndFilter, null),
            (CilOperation.Rethrow, null), .. QuotientBodies.Apply(CilOperation.Divide), QuotientBodies.Return]);
        Assert.Empty(Read(filtered with { ExceptionRegions = [new(CilExceptionRegionKind.Filter, 0, 1, 6, 1, null, 1)] }).Divisions);
    }

    [Fact]
    public void RejectsAMissingGraph() => Assert.Throws<ArgumentNullException>(() => new QuotientCandidateReader().Read(null!));

    // try { protect } finally { handle }, then the dividend over local 1.
    private static CilMethodBody Guarded((CilOperation, CilOperand?)[] protect, (CilOperation, CilOperand?)[] handle, (CilOperation, CilOperand?) dividend) =>
        QuotientBodies.Body([.. protect, QuotientBodies.Branch(CilOperation.Leave, 6), .. handle, (CilOperation.EndFinally, null),
            dividend, QuotientBodies.Load(1), (CilOperation.Divide, null), (CilOperation.Pop, null), QuotientBodies.Return])
        with
        { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 3, 3, 3, null, null)] };

    private static QuotientOperand? Divisor((CilOperation, CilOperand?) push)
    {
        var divisions = Read(QuotientBodies.Body(QuotientBodies.Load(0), push, (CilOperation.Divide, null), (CilOperation.Pop, null), QuotientBodies.Return)).Divisions;
        return divisions.TryGetValue(2, out var division) ? division.Key.Divisor : null;
    }

    private static QuotientCandidates Read(CilMethodBody body, ImmutableArray<CliValueKind>? stack = null) =>
        new QuotientCandidateReader().Read(QuotientBodies.Validated(body, stack));
}
