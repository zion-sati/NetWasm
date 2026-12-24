// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantArgumentProgramReducerTests;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class ReceiverFlowSummaryFingerprintsTests
{
    [Fact]
    public void KeepsTheFingerprintOfEachSummarysGraphByMethod()
    {
        var body = Managed();
        var summary = new ReceiverFlowSummary([], [], [], [], []);
        var fingerprints = new ReceiverFlowSummaryFingerprints();

        fingerprints.Summarized(body, summary);

        var (name, fingerprint) = Assert.Single(fingerprints.Fingerprints);
        Assert.Equal(body.Method.CanonicalName, name);
        Assert.Equal(ReceiverFlowFingerprint.OfGraph(name, summary), fingerprint);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var fingerprints = new ReceiverFlowSummaryFingerprints();
        Assert.Throws<ArgumentNullException>("body", () => fingerprints.Summarized(null!, new([], [], [], [], [])));
        Assert.Throws<ArgumentNullException>("summary", () => fingerprints.Summarized(Managed(), null!));
    }
}
