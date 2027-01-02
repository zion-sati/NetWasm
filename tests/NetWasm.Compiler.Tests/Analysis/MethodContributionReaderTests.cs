// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Analysis;

// A method analyzed alone contributes what a full compile records of it.
public sealed class MethodContributionReaderTests
{
    private static readonly ReachableMethodAnalysis Analysis =
        EditedMethodFixtures.Analysis(EditedMethodFixtures.Method(0x06000001)) with { Contribution = new(5, 5) };

    [Fact]
    public void WithoutTheFlowAMethodContributesWhatItAddsItself()
    {
        Assert.Equal(new InputFingerprint(5, 5), new OwnContributionReader().Read(Analysis, static _ => true));
        Assert.Equal("analysis", Assert.Throws<ArgumentNullException>(() => new OwnContributionReader().Read(null!, static _ => true)).ParamName);
    }

    [Fact]
    public void WithTheFlowItAlsoContributesWhatItGivesIt()
    {
        var reader = new FlowContributionReader(new Flow());

        Assert.Equal(MethodFlowContributionRecorder.Combine(new(5, 5), new(1, 0)), reader.Read(Analysis, static site => site == "site"));
        Assert.Equal(MethodFlowContributionRecorder.Combine(new(5, 5), new(0, 0)), reader.Read(Analysis, static _ => false));
        Assert.Equal("analysis", Assert.Throws<ArgumentNullException>(() => reader.Read(null!, static _ => true)).ParamName);
        Assert.Equal("flow", Assert.Throws<ArgumentNullException>(static () => new FlowContributionReader(null!)).ParamName);
    }

    private sealed class Flow : IReceiverFlowFingerprinter
    {
        public InputFingerprint Fingerprint(ManagedMethodBody body, Func<string, bool> isDispatchSite)
        {
            Assert.Same(Analysis.Body, body);
            return new(isDispatchSite("site") ? 1u : 0u, 0);
        }
    }
}
