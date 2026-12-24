// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines;

public sealed class KeptInstructionDeciderTests
{
    // Blocking an instruction does not remove it, and there is none past the end.
    [Fact]
    public void OnlyAnInstructionThatIsNotRemovedIsKept()
    {
        var rewrite = new MoveNextRewrite(3);
        rewrite.Removed[1] = true;
        rewrite.Blocked[2] = true;

        Assert.Equal([true, false, true, false], Enumerable.Range(0, 4).Select(position => new KeptInstructionDecider().Keeps(rewrite, position)));
    }

    [Fact]
    public void TheRewriteIsRequired() => Assert.Throws<ArgumentNullException>("rewrite", () => new KeptInstructionDecider().Keeps(null!, 0));
}
