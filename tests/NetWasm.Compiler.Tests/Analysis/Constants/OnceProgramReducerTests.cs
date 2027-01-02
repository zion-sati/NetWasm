// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class OnceProgramReducerTests
{
    [Fact]
    public void ALaterRoundsProgramIsLeftAsItIs()
    {
        var inner = new Counting();
        var once = new OnceProgramReducer(inner);
        Assert.Single(once.Reduce(ValidationTestData.Program(), ReachabilityRoots.Empty));
        Assert.Empty(once.Reduce(ValidationTestData.Program(), ReachabilityRoots.Empty));
        Assert.Equal(1, inner.Calls);
    }

    private sealed class Counting : IReachableProgramReducer
    {
        public int Calls { get; private set; }

        public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
        {
            Calls++;
            return ImmutableDictionary<string, CilMethodBody>.Empty.Add("M", ValidationTestData.ManagedMethodBody().Body);
        }
    }
}
