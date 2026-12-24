// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstructorBlockStateFixture;

public sealed class ConstructorFieldAccessRecorderTests
{
    private readonly ConstructorFieldAccessRecorder _recorder = new();

    [Fact]
    public void AStoreSetsAFollowedFieldOnly()
    {
        var state = State(failures: null);
        _recorder.Record(Second, isStore: true, state);
        _recorder.Record(Unfollowed, isStore: true, state);
        Assert.Equal([false, true], state.Stored);
    }

    // Before the walk's last pass nothing fails; in it, a load of a followed field not set yet fails it.
    [Fact]
    public void ALoadFailsAFieldNotSetYetInTheLastPassOnly()
    {
        var first = State(failures: null);
        _recorder.Record(First, isStore: false, first);
        Assert.Equal([false, false], first.Stored);
        var failures = new bool[2];
        var last = State(failures, [false, true]);
        _recorder.Record(First, isStore: false, last);
        _recorder.Record(Second, isStore: false, last);
        _recorder.Record(Unfollowed, isStore: false, last);
        Assert.Equal([true, false], failures);
    }

    [Fact]
    public void TheStateIsRequired() => Assert.Throws<ArgumentNullException>("state", () => _recorder.Record(First, isStore: true, null!));
}
