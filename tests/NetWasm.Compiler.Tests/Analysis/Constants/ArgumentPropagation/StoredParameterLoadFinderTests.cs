// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class StoredParameterLoadFinderTests
{
    // ldarg.0; brfalse 4; ldc.i4 2; starg 0; ldarg.0; ret
    private static readonly ManagedMethodBody Body = Bodied(Static(1, CliValueKind.I4),
        At(0, CilOperation.LoadArgument, 0), Branch(1, CilOperation.BranchIfFalse, 4), Constant(2, 2),
        At(3, CilOperation.StoreArgument, 0), At(4, CilOperation.LoadArgument, 0), Instruction(5, CilOperation.Return));

    private static StoredParameterLoads Find(IReachingStores stores, HashSet<ScalarConstant>? values, params int[] stored)
    {
        var finder = new StoredParameterLoadFinder(stores);
        return finder.Find(Body, [values], [.. stored]);
    }

    [Fact]
    public void GivesTheConstantToTheLoadsNoStoreReaches()
    {
        var found = Find(new ReachingStores(StoredSlots.Arguments), Set(7), 0);

        Assert.Equal([0], found.Loads);
        Assert.Equal(Int(7), found.Known[0]);
    }

    [Theory]
    [InlineData(new[] { 7, 8 }, true)]
    [InlineData(null, true)]
    [InlineData(new[] { 7 }, false)]
    public void FollowsNothingWithoutOneValueForAStoredParameter(int[]? values, bool stored)
    {
        var found = Find(new Unfollowed(), values is null ? null : Set(values), stored ? [0] : []);

        Assert.Empty(found.Loads);
        Assert.Null(found.Known[0]);
    }

    [Fact]
    public void LeavesEveryLoadOfABodyTooLargeToFollow()
    {
        var found = Find(new Unfollowed(followed: true), Set(7), 0);

        Assert.Empty(found.Loads);
        Assert.Equal(Int(7), found.Known[0]);
        Assert.Throws<ArgumentNullException>(() => new StoredParameterLoadFinder(null!));
    }

    // Follows nothing; asked only where there is a slot to follow.
    private sealed class Unfollowed(bool followed = false) : IReachingStores
    {
        public IReadOnlyDictionary<int, ImmutableArray<int>>? Resolve(ControlFlowGraph graph, IReadOnlySet<int> slots)
        {
            Assert.True(followed);
            return null;
        }
    }
}
