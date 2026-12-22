// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

public sealed class AddressOffsetRangeFinderTests
{
    private static readonly CilInstruction Pop = Op(CilOperation.Pop);
    private static readonly CilInstruction AddElements = Call(RuntimeIntrinsic.UnsafeAdd, UInt64Type, Address, Int);
    private readonly Ranges _ranges = new();

    // 0 ldsflda; 1 ldc.i4; 2 call; 3 pop; 4 ret, the range read where the call starts.
    [Fact]
    public void AnIntOffsetGoesItsRangesHighElement()
    {
        _ranges.At[2] = [null, new(0, 3)];

        Assert.Equal(new Dictionary<int, Int128> { [2] = 24 }, Find(Table(32), Constant(3), AddElements, Pop));
        Assert.Equal([2], _ranges.Asked!);
    }

    [Fact]
    public void AByteOffsetGoesItsRangesHigh()
    {
        _ranges.At[2] = [null, new(1, 5)];

        Assert.Equal(new Dictionary<int, Int128> { [2] = 5 },
            Find(Table(32), Constant(3), Call(RuntimeIntrinsic.UnsafeAddByteOffset, null, Address, Int), Pop));
    }

    [Theory]
    [InlineData(CilOperation.ConvertNativeInt)]
    [InlineData(CilOperation.ConvertNativeUInt)]
    public void ANativeOffsetsRangeIsReadBeforeItsConversion(CilOperation conversion)
    {
        _ranges.At[2] = [null, new(0, 2)];

        Assert.Equal(new Dictionary<int, Int128> { [3] = 16 },
            Find(Table(32), Constant(3), Op(conversion), Call(RuntimeIntrinsic.UnsafeAdd, UInt64Type, Address, Native), Pop));
        Assert.Equal([2], _ranges.Asked!);
    }

    [Fact]
    public void ANativeOffsetNothingInItsBlockConvertedIsUnknown()
    {
        var native = Call(RuntimeIntrinsic.UnsafeAdd, UInt64Type, Address, Native);

        Assert.Empty(Find(Table(32), Op(CilOperation.LoadArgument, 0), native, Pop));
        // The call starts a block: a branch past the conversion enters there.
        Assert.Empty(Find(Table(32), Op(CilOperation.LoadArgument, 0), Op(CilOperation.LoadArgument, 1),
            Op(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)), Op(CilOperation.ConvertNativeInt), native, Pop));
        Assert.Null(_ranges.Asked);
    }

    [Fact]
    public void ACallThatDoesNotOffsetByAKnownSizeIsNotAsked()
    {
        Assert.Empty(Find(Table(32), Constant(3), Call(RuntimeIntrinsic.UnsafeAdd, Pair, Address, Int), Pop));
        Assert.Empty(Find(Table(32), Constant(3), Call(RuntimeIntrinsic.UnsafeAdd, null, Address, Int), Pop));
        Assert.Empty(Find(Table(32), Constant(3), Call(RuntimeIntrinsic.UnsafeAs, null, Address, Int), Pop));
        Assert.Empty(Find(Table(32), Call(RuntimeIntrinsic.UnsafeAdd, UInt64Type, Address), Pop));
        Assert.Empty(Find(Table(32), Constant(3), Call("Other", UInt64Type, Address, Int), Pop));
        Assert.Null(_ranges.Asked);
    }

    [Fact]
    public void ABodyWithoutInitialDataIsNotAsked()
    {
        Assert.Empty(Find(Table(0), Constant(3), AddElements, Pop));
        Assert.Null(_ranges.Asked);
    }

    [Fact]
    public void AnOffsetThatMayGoBackOrFurtherThanAnInt32IsLeftOut()
    {
        Assert.Empty(Find(Table(32), Constant(3), AddElements, Pop));
        foreach (var stack in (ImmutableArray<IntegerRange?>[])[[], [null, null], [null, new(-1, 3)], [null, new(0, (Int128)int.MaxValue + 1)]])
        {
            _ranges.At[2] = stack;
            Assert.Empty(Find(Table(32), Constant(3), AddElements, Pop));
        }
    }

    [Fact]
    public void AFlowIsRequired() => Assert.Throws<ArgumentNullException>("controlFlow", () => Finder().Find(null!));

    private AddressOffsetRangeFinder Finder() => new(new StaticDataRoomReader(), new IntrinsicCalls(), _ranges);

    private IReadOnlyDictionary<int, Int128> Find(params CilInstruction[] code) => Finder().Find(Flow([.. code, Op(CilOperation.Return)]));

    private sealed class Ranges : IIntegerRangeAnalysis
    {
        public Dictionary<int, ImmutableArray<IntegerRange?>> At { get; } = [];

        public IReadOnlySet<int>? Asked { get; private set; }

        public IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>> StacksAt(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> offsets)
        {
            Asked = offsets;
            return At;
        }
    }
}
