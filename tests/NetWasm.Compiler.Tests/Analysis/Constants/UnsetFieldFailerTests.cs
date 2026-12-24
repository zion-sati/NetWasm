// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstructorBlockStateFixture;

public sealed class UnsetFieldFailerTests
{
    // What failed before stays failed, and nothing is seen.
    [Fact]
    public void EveryFieldNotSetYetFailsInTheLastPassOnly()
    {
        new UnsetFieldFailer().Fail(State(failures: null));
        var failures = new bool[2];
        var state = State(failures, [false, true]);
        new UnsetFieldFailer().Fail(state);
        Assert.Equal([true, false], failures);
        Assert.False(state.Escaped);
        new UnsetFieldFailer().Fail(State(failures, [true, false]));
        Assert.Equal([true, true], failures);
    }

    [Fact]
    public void TheStateIsRequired() => Assert.Throws<ArgumentNullException>("state", () => new UnsetFieldFailer().Fail(null!));
}
