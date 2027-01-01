// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Reductions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Analysis.Reductions;

public sealed class FollowingProgramReducerTests
{
    private static readonly ManagedMethodBody Method = ConstantArgumentProgramReducerTests.Managed();

    [Theory]
    [InlineData(true, "first")]
    [InlineData(false, "following")]
    public void TheSecondRunsWhereTheFirstChangesNothing(bool changes, string changed)
    {
        var following = new Changes("following");
        var reducer = new FollowingProgramReducer(changes ? new Changes("first") : new Changes(), following);

        Assert.Equal([changed], reducer.Reduce(ConstantArgumentProgramReducerTests.Program(Method), ReachabilityRoots.Empty).Keys);
        Assert.Equal(!changes, following.Ran);
    }

    [Fact]
    public void BothAreRequired()
    {
        Assert.Throws<ArgumentNullException>("first", () => new FollowingProgramReducer(null!, new Changes()));
        Assert.Throws<ArgumentNullException>("following", () => new FollowingProgramReducer(new Changes(), null!));
    }

    private sealed class Changes(params string[] methods) : IReachableProgramReducer
    {
        internal bool Ran { get; private set; }

        public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
        {
            Ran = true;
            return methods.ToImmutableDictionary(static name => name, static _ => Method.Body);
        }
    }
}
