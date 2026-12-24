// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync;

public sealed class CilLivenessTests
{
    // Two locals and two arguments, the second of each exposed; the first of each is live after offset 4.
    private static readonly CilLiveness Liveness = new(new() { [4] = 0, [8] = 1 }, new BitArray([false, true]),
        new BitArray([false, true]), 2, new() { [0] = [2, 0, 1] });

    [Fact]
    public void AVariableIsLiveWhenRecordedOrExposed()
    {
        Assert.True(Liveness.LocalLiveAfter(4, 0));
        Assert.True(Liveness.LocalLiveAfter(8, 1));
        Assert.True(Liveness.ArgumentLiveAfter(4, 0));
        Assert.True(Liveness.ArgumentLiveAfter(8, 1));
        var (locals, arguments) = Liveness.LiveAfter(4);
        Assert.Equal([0, 1], locals);
        Assert.Equal([0, 1], arguments);
    }

    [Fact]
    public void AnOffsetNotRecordedIsTheCallersError() =>
        Assert.Contains("IL_0008", Assert.Throws<InvalidOperationException>(() => Liveness.LiveAfter(8)).Message, StringComparison.Ordinal);
}
