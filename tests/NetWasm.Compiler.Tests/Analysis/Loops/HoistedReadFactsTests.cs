// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

public sealed class HoistedReadFactsTests
{
    [Fact]
    public void NoLoopAroundProvesNothing()
    {
        Assert.Empty(HoistedReadFacts.None.NonNull);
        Assert.Empty(HoistedReadFacts.None.Initialized);
    }

    // The moved runs' receivers are not null and their statics' types initialized, added to what was proven.
    [Fact]
    public void MovedRunsAddTheirReceiversAndTheirStaticsTypes()
    {
        var facts = new HoistedReadFacts([(true, 0)], ["Fixture.Holder"]).With([
            Run([(false, 1)], ["Fixture.Other"]),
            Run([(true, 0)], ["Fixture.Holder"]),
        ]);

        Assert.True(facts.NonNull.SetEquals([(true, 0), (false, 1)]));
        Assert.True(facts.Initialized.SetEquals(["Fixture.Holder", "Fixture.Other"]));
    }

    private static InvariantRun Run((bool, int)[] receivers, string[] statics) =>
        new(0, 1, null, [.. statics], [.. receivers], Height: 1, Worth: true, ReadsFields: true, Typed: true);
}
