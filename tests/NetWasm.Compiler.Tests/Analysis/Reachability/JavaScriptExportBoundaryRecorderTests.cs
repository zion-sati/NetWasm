// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class JavaScriptExportBoundaryRecorderTests
{
    private readonly ExpansionSession _closure = new();
    private readonly CountedFailureRooter _rooter = new();

    [Fact]
    public void TheFirstBoundaryIsNotedAndMayRootTheOffer()
    {
        var recorder = new JavaScriptExportBoundaryRecorder(_rooter);

        recorder.Record(_closure.Session);
        recorder.Record(_closure.Session);

        Assert.True(_closure.Ledger.HasJavaScriptExportBoundary);
        Assert.Equal(1, _rooter.Roots);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new JavaScriptExportBoundaryRecorder(null!));
        Assert.Throws<ArgumentNullException>(() => new JavaScriptExportBoundaryRecorder(_rooter).Record(null!));
    }
}
