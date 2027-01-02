// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class NullTestedArgumentReaderTests
{
    private static readonly MethodInstanceModel Owner = Method("Owner", 1, 2, returns: false);
    private static readonly (CilOperation, CilOperand?, int) End = Row(CilOperation.Return, 0);

    [Theory]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    public void ABranchOnALoadedArgumentTestsIt(CilOperation branch) =>
        Assert.Equal(1, Read([Argument(1, 0), Row(branch, 1, Target(2)), End]));

    [Fact]
    public void ACopyByDupOrThroughOneLocalIsTheArgument()
    {
        Assert.Equal(1, Read([Argument(1, 0), Row(CilOperation.Duplicate, 1), Store(0, 2), Branch(4), End]));
        Assert.Equal(1, Read([Argument(1, 0), Store(0, 1), Load(0), Branch(4), End]));
        // The last store before the load counts, and a store to another local doesn't.
        Assert.Equal(1, Read([Argument(0, 0), Store(0, 1), Argument(1, 0), Store(0, 1), Argument(0, 0), Store(1, 1), Load(0), Branch(8), End]));
    }

    [Fact]
    public void AnyOtherValueIsNone()
    {
        Assert.Null(Read([Constant(1, 0), Branch(2), End]));
        Assert.Null(Read([Row(CilOperation.Nop, 0), End]));
        Assert.Null(Read([Argument(1, 0), Store(0, 1), Load(0), Branch(4), End], addressed: 0));
        Assert.Null(Read([Argument(1, 0), Store(0, 1), Load(0), Store(1, 1), Load(1), Branch(6), End]));
        Assert.Null(Read([Load(0), Branch(2), End]));
        // The local was loaded in an earlier block, and the value the paths leave comes from two instructions.
        Assert.Null(Read([Argument(1, 0), Store(0, 1), Load(0), Argument(0, 1), Row(CilOperation.BranchIfTrue, 2, Target(5)), Row(CilOperation.BranchIfTrue, 1, Target(6)), End], block: 1));
        Assert.Null(Read([Argument(0, 0), Branch(4), Argument(1, 0), Row(CilOperation.Branch, 1, Target(5)), Argument(1, 0), Row(CilOperation.BranchIfTrue, 1, Target(6)), End], block: 3));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var (validated, origins) = Analyze(Body(Owner, End));
        var reader = new NullTestedArgumentReader();
        var none = ImmutableHashSet<int>.Empty;

        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, origins, 0, none));
        Assert.Throws<ArgumentNullException>(() => reader.Read(validated, null!, 0, none));
        Assert.Throws<ArgumentNullException>(() => reader.Read(validated, origins, 0, null!));
    }

    private static int? Read((CilOperation, CilOperand?, int)[] rows, int block = 0, params int[] addressed)
    {
        var (validated, origins) = Analyze(Body(Owner, rows));
        return new NullTestedArgumentReader().Read(validated, origins, block, addressed.ToHashSet());
    }

    private static CilOperand.BranchTarget Target(int offset) => new(offset);

    private static (CilOperation, CilOperand?, int) Branch(int target) => Row(CilOperation.BranchIfTrue, 1, Target(target));

    private static (CilOperation, CilOperand?, int) Store(int local, int height) => Row(CilOperation.StoreLocal, height, new CilOperand.Index(local));

    private static (CilOperation, CilOperand?, int) Load(int local) => Row(CilOperation.LoadLocal, 0, new CilOperand.Index(local));
}
