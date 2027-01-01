// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.EditedMethods;

public sealed class AddressedMethodAnalyzerTests
{
    private static readonly MethodInstanceModel Method = EditedMethodFixtures.Method(0x06000001);
    private static readonly CilMethodBody Forwarding = EditedMethodFixtures.Analysis(Method).Body.Body, Reduced = EditedMethodFixtures.Analysis(Method).Body.Body;

    // A round of the reductions left the body it is given, whichever it was before.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void AnIntrinsicHasTheBodyThatForwardsToIt(bool isIntrinsic, bool isReduced)
    {
        var request = new ReachableMethodRequest(Method) { RewrittenBody = isReduced ? Reduced : null, IsSettled = true };
        ReachableMethodRequest? analyzed = null;
        var analysis = EditedMethodFixtures.Analysis(Method);
        var analyzer = new AddressedMethodAnalyzer(
            EmissionFixtures.Fake<IReachableMethodAnalyzer>((_, arguments) => { analyzed = (ReachableMethodRequest)arguments[0]!; return analysis; }), Bodies(isIntrinsic));

        Assert.Same(analysis, analyzer.Analyze(request));

        Assert.Equal(isReduced ? request : request with { RewrittenBody = isIntrinsic ? Forwarding : null }, analyzed);
        Assert.Throws<ArgumentNullException>("request", () => analyzer.Analyze(null!));
    }

    [Fact]
    public void NeedsItsActors()
    {
        Assert.Throws<ArgumentNullException>("inner", static () => new AddressedMethodAnalyzer(null!, Bodies(true)));
        Assert.Throws<ArgumentNullException>("bodies", static () => new AddressedMethodAnalyzer(EmissionFixtures.Fake<IReachableMethodAnalyzer>(static (_, _) => null), null!));
    }

    private static IIntrinsicAddressBodyPlanner Bodies(bool isIntrinsic) =>
        EmissionFixtures.Fake<IIntrinsicAddressBodyPlanner>((_, _) => isIntrinsic ? new ReachableMethodRequest(Method) { RewrittenBody = Forwarding } : null);
}
