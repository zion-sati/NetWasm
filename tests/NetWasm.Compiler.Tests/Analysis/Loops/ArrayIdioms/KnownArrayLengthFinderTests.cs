// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

public sealed class KnownArrayLengthFinderTests
{
    private readonly KnownArrayLengthFinder _finder = new();

    // new int[16] stored once, ahead of any branch.
    private static CilInstruction[] NewArray(int local = 1, int length = 16) =>
    [
        Constant(length), At(0, CilOperation.NewArray, new CilOperand.TypeIdentity(I4)), Local(CilOperation.StoreLocal, local),
    ];

    private IReadOnlyDictionary<int, int> Find(params CilInstruction[] instructions) =>
        _finder.Find(Body(Numbered(instructions)));

    [Fact]
    public void FindsTheLocalsStoredOnceFromANewArrayOfAConstantLength()
    {
        var lengths = Find([.. NewArray(), .. NewArray(2, 0), At(0, CilOperation.Return)]);

        Assert.Equal(new Dictionary<int, int> { [1] = 16, [2] = 0 }, lengths);
    }

    [Fact]
    public void LeavesOutALocalStoredTwice() =>
        Assert.Empty(Find([.. NewArray(), .. NewArray(), At(0, CilOperation.Return)]));

    [Fact]
    public void LeavesOutALocalWhoseAddressIsTaken() =>
        Assert.Empty(Find([.. NewArray(), Local(CilOperation.LoadLocalAddress, 1), At(0, CilOperation.Return)]));

    [Fact]
    public void KeepsALocalWhenAnotherLocalsAddressIsTaken() =>
        Assert.Equal(16, Find([.. NewArray(), Local(CilOperation.LoadLocalAddress, 2), At(0, CilOperation.Return)])[1]);

    [Theory]
    [InlineData(CilOperation.Throw)]
    [InlineData(CilOperation.Rethrow)]
    [InlineData(CilOperation.EndFinally)]
    [InlineData(CilOperation.EndFilter)]
    [InlineData(CilOperation.Return)]
    public void LeavesOutAStoreAfterTheFirstControlTransfer(CilOperation transfer) =>
        Assert.Empty(Find([At(0, transfer), .. NewArray()]));

    [Fact]
    public void LeavesOutAStoreAfterTheFirstBranch() =>
        Assert.Empty(Find([Target(CilOperation.Branch, 1), .. NewArray()]));

    [Fact]
    public void LeavesOutANegativeLength() =>
        Assert.Empty(Find([.. NewArray(length: -1), At(0, CilOperation.Return)]));

    [Fact]
    public void LeavesOutALengthThatIsNotAConstant() =>
        Assert.Empty(Find(
            Local(CilOperation.LoadArgument, 0), At(0, CilOperation.NewArray, new CilOperand.TypeIdentity(I4)),
            Local(CilOperation.StoreLocal, 1), At(0, CilOperation.Return)));

    [Fact]
    public void LeavesOutAStoreOfSomethingElse() =>
        Assert.Empty(Find(Constant(1), Constant(16), Local(CilOperation.StoreLocal, 1), At(0, CilOperation.Return)));

    [Fact]
    public void LeavesOutAStoreTooEarlyToHoldANewArray() =>
        Assert.Empty(Find(Constant(16), Local(CilOperation.StoreLocal, 1), At(0, CilOperation.Return)));

    // A handler may read the local before the store ran.
    [Theory]
    [InlineData(0, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void KeepsOnlyAStoreAheadOfTheFirstProtectedRegion(int tryOffset, bool kept)
    {
        var body = Body(Numbered([.. NewArray(), At(0, CilOperation.Return)])) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, tryOffset, 1, 4, 1, null, null)],
        };

        Assert.Equal(kept, _finder.Find(body).ContainsKey(1));
    }
}
