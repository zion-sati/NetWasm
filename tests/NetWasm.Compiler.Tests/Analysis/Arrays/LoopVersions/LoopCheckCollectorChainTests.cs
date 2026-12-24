// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.LoopVersions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions.LoopVersionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions;

public sealed class LoopCheckCollectorChainTests
{
    [Theory]
    [InlineData(true, true, 1, 0)]
    [InlineData(false, true, 1, 1)]
    [InlineData(false, false, 1, 1)]
    public void AsksEachKindUntilOneTakesTheCheck(bool first, bool second, int askedFirst, int askedSecond)
    {
        var one = new FakeCollector(first);
        var other = new FakeCollector(second);

        var taken = new LoopCheckCollectorChain([one, other]).Collect(Candidate(Read(0), Read(Length)), new LoopCheckSet());

        Assert.Equal(first || second, taken);
        Assert.Equal((askedFirst, askedSecond), (one.Asked, other.Asked));
    }

    [Fact]
    public void RequiresItsCollaborators() =>
        Assert.Throws<ArgumentNullException>(() => new LoopCheckCollectorChain(null!));

    private sealed class FakeCollector(bool takes) : ILoopCheckCollector
    {
        public int Asked { get; private set; }

        public bool Collect(LoopCheckCandidate candidate, LoopCheckSet checks)
        {
            Asked++;
            return takes;
        }
    }
}
