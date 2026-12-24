// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines;

public sealed class InstructionDropperTests
{
    [Fact]
    public void WhatIsDroppedIsRemovedAndBlocked()
    {
        var rewrite = new MoveNextRewrite(6);

        new InstructionDropper().Drop(rewrite, 2, 2);

        Assert.Equal([2, 3], Marked(rewrite.Removed));
        Assert.Equal([2, 3], Marked(rewrite.Blocked));
        Assert.Empty(rewrite.Replaced);
    }

    [Fact]
    public void TheRewriteIsRequired() => Assert.Throws<ArgumentNullException>("rewrite", () => new InstructionDropper().Drop(null!, 0, 1));
}
