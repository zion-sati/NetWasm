// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.NullChecks.ByRefs;

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

using static ByRefFixture;

public sealed class NonNullSlotRecorderTests
{
    [Fact]
    public void EachSlotKeepsTheBlocksInTheOrderTheyShowedIt()
    {
        var evidence = new ByRefEvidence();
        var recorder = new NonNullSlotRecorder();

        recorder.Record(Local(0), 3, evidence);
        recorder.Record(Argument(0), 4, evidence);
        recorder.Record(Local(0), 1, evidence);

        Assert.Equal([3, 1], evidence.ShownNonNull[Local(0)]);
        Assert.Equal([4], evidence.ShownNonNull[Argument(0)]);
        Assert.Equal(2, evidence.ShownNonNull.Count);
    }

    [Fact]
    public void TheEvidenceIsRequired() =>
        Assert.Throws<ArgumentNullException>("evidence", () => new NonNullSlotRecorder().Record(Local(0), 0, null!));
}
