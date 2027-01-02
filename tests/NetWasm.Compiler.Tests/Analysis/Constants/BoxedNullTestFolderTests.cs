// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class BoxedNullTestFolderTests
{
    private static readonly CliTypeIdentity Integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly BoxPresence.WhenSet Set = new(new(HasValue, Nullable(Integer), HasValue.SignatureType));

    [Theory]
    [InlineData(CilOperation.BranchIfTrue, true, CilOperation.Branch)]
    [InlineData(CilOperation.BranchIfTrue, false, CilOperation.Nop)]
    [InlineData(CilOperation.BranchIfFalse, true, CilOperation.Nop)]
    [InlineData(CilOperation.BranchIfFalse, false, CilOperation.Branch)]
    public void AKnownAnswerDecidesTheBranch(CilOperation branch, bool present, CilOperation expected)
    {
        var target = new CilOperand.BranchTarget(9);
        var rewritten = Fold(Known(present), Instruction(1, branch, target))!;

        Assert.Equal(CilOperation.Pop, rewritten[0].Operation);
        Assert.Equal(expected, rewritten[1].Operation);
        Assert.Equal(expected == CilOperation.Branch ? target : new CilOperand.None(), rewritten[1].Operand);
    }

    [Theory]
    [InlineData(CilOperation.CompareEqual, true, 0)]
    [InlineData(CilOperation.CompareEqual, false, 1)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, true, 1)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, false, 0)]
    public void AKnownAnswerIsTheComparisonsValue(CilOperation comparison, bool present, int expected)
    {
        var rewritten = Fold(Known(present), Instruction(1, CilOperation.LoadNull), Instruction(2, comparison))!;

        Assert.Equal([CilOperation.Pop, CilOperation.LoadInt32, CilOperation.Nop], rewritten.Values.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(expected), rewritten[1].Operand);
    }

    [Fact]
    public void ANullablesBranchTestsItsField()
    {
        var rewritten = Fold(Set, Instruction(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(9)))!;

        // The branch stays as it is.
        var field = Assert.Single(rewritten).Value;
        Assert.Equal((CilOperation.LoadField, new CilOperand.FieldInstance(Set.HasValue)), (field.Operation, field.Operand));
    }

    [Fact]
    public void ANullablesComparisonComparesItsFieldWithZero()
    {
        var rewritten = Fold(Set, Instruction(1, CilOperation.LoadNull), Instruction(2, CilOperation.CompareEqual))!;

        Assert.Equal([CilOperation.LoadField, CilOperation.LoadInt32], rewritten.Values.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(0), rewritten[1].Operand);
    }

    [Fact]
    public void LeavesWhatIsNoNullTest()
    {
        Assert.Null(Fold(Known(true)));
        Assert.Null(Fold(Known(true), Instruction(1, CilOperation.LoadNull)));
        Assert.Null(Fold(Known(true), Instruction(1, CilOperation.LoadNull), Instruction(2, CilOperation.CompareLessThanSigned)));
        Assert.Null(Fold(Known(true), Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(1)), Instruction(2, CilOperation.CompareEqual)));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var folder = new BoxedNullTestFolder();
        Assert.Throws<ArgumentNullException>(() => folder.TryFold([], 0, 1, null!, new Dictionary<int, CilInstruction>()));
        Assert.Throws<ArgumentNullException>(() => folder.TryFold([], 0, 1, Set, null!));
    }

    private static BoxPresence Known(bool present) => present ? new BoxPresence.Always() : new BoxPresence.Never();

    // What becomes of a box and the operations after it; null where the folder leaves them.
    private static SortedDictionary<int, CilInstruction>? Fold(BoxPresence presence, params CilInstruction[] after)
    {
        ImmutableArray<CilInstruction> operations = [Instruction(0, CilOperation.Box, new CilOperand.TypeIdentity(Integer)), .. after];
        var rewritten = new SortedDictionary<int, CilInstruction>();
        var folded = new BoxedNullTestFolder().TryFold(operations, 0, 1, presence, rewritten);
        Assert.Equal(folded, rewritten.Count != 0);
        return folded ? rewritten : null;
    }
}
