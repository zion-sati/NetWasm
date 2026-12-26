// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class SettlingProgramReducerTests
{
    // Two rounds change something, the third nothing; the inner reduction would change something again after that.
    [Fact]
    public void ItRunsUntilItChangesNothingAndNeverAgain()
    {
        var inner = new Changing([true, true, false, true]);
        var settling = new SettlingProgramReducer(inner);

        var changes = Enumerable.Range(0, 5)
            .Select(_ => settling.Reduce(ValidationTestData.Program(), ReachabilityRoots.Empty).Count).ToArray();

        Assert.Equal([1, 1, 0, 0, 0], changes);
        Assert.Equal(3, inner.Calls);
    }

    private sealed class Changing(bool[] rounds) : IReachableProgramReducer
    {
        public int Calls { get; private set; }

        public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots) =>
            rounds[Calls++]
                ? ImmutableDictionary<string, CilMethodBody>.Empty.Add("M", ValidationTestData.ManagedMethodBody().Body)
                : ImmutableDictionary<string, CilMethodBody>.Empty;
    }
}
