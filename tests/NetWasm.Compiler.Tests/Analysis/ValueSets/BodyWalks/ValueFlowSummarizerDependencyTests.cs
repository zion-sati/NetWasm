// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.BodyWalks;

// The summarizer reads its steps when it is made, so the shared guard test cannot give it placeholders.
public sealed class ValueFlowSummarizerDependencyTests
{
    [Fact]
    public void RejectsMissingServices()
    {
        var (unknown, carried) = (new UnknownValueStep(), new CarriedSlotClassifier(false));
        var (variables, connector) = (new TrackedVariablesFactory(Types(), new ArgumentTypeReader(), TrackedVariables.Allowance), new BlockValueConnector(carried));
        Assert.Throws<ArgumentNullException>("steps", () => new ValueFlowSummarizer(null!, unknown, variables, carried, connector));
        Assert.Throws<ArgumentNullException>("unknown", () => new ValueFlowSummarizer([], null!, variables, carried, connector));
        Assert.Throws<ArgumentNullException>("variables", () => new ValueFlowSummarizer([], unknown, null!, carried, connector));
        Assert.Throws<ArgumentNullException>("carried", () => new ValueFlowSummarizer([], unknown, variables, null!, connector));
        Assert.Throws<ArgumentNullException>("connector", () => new ValueFlowSummarizer([], unknown, variables, carried, null!));
    }
}
