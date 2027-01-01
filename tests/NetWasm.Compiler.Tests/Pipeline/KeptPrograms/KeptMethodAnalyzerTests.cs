// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Tests.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.KeptPrograms.KeptProgramFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class KeptMethodAnalyzerTests
{
    private static readonly ManagedCallSite Call = new(new(new ManagedMethodIdentity(Other.CanonicalName), 3), ManagedCallOperation.Direct, new ManagedMethodIdentity(Edited.CanonicalName), Edited, null);
    private static readonly ReachableMethodAnalysis Found = Calling(Analyzed(Other, "kept"), Call);

    private readonly List<ReachableMethodRequest> _asked = [];
    private ReachableMethodAnalysis _found = Found;
    private int _analyses;

    [Fact]
    public void AMethodIsAnalyzedAsItIsWritten()
    {
        var callSites = new ConcurrentDictionary<ManagedCallSiteKey, ManagedCallSite>();
        var analyzer = Analyzer(callSites);

        Assert.Equal(0, _analyses);
        Assert.Same(Found.Body.ControlFlow, analyzer.Analyze(Other, null));
        Assert.Same(Found.Body.ControlFlow, analyzer.Analyze(Other, null));
        Assert.Equal(1, _analyses);
        Assert.Equal([Call], callSites.Values);
        Assert.All(_asked, static request => Assert.Equal((Other, null, false), (request.Method, request.RewrittenBody, request.IsSettled)));
    }

    // The program's own list has such a call once the program makes the compared type.
    [Fact]
    public void TheCallsBehindAComparisonWithATypeAreKept()
    {
        var behind = Call with { Key = new(new ManagedMethodIdentity(Other.CanonicalName), 9) };
        _found = Found with { TypeSwitchGroups = [new TypeSwitchGroup(null!, -1, Calling(Found, behind).Instructions, [], [])] };
        var callSites = new ConcurrentDictionary<ManagedCallSiteKey, ManagedCallSite>();

        Analyzer(callSites).Analyze(Other, null);

        Assert.Equal([3, 9], callSites.Keys.Select(static key => key.InstructionOffset).Order());
    }

    // Nothing reduces or optimizes what the last compile settled on.
    [Fact]
    public void ARewrittenBodyIsAnalyzedAsTheLastCompileLeftIt()
    {
        var rewritten = Body(Other).Body;

        Analyzer([]).Analyze(Other, rewritten);

        var request = Assert.Single(_asked);
        Assert.Same(rewritten, request.RewrittenBody);
        Assert.True(request.IsSettled);
    }

    private static ReachableMethodAnalysis Calling(ReachableMethodAnalysis method, ManagedCallSite call) =>
        method with { Instructions = method.Instructions with { CallSites = [call] } };

    private IKeptMethodAnalyzer Analyzer(ConcurrentDictionary<ManagedCallSiteKey, ManagedCallSite> callSites) =>
        new KeptMethodAnalyzerFactory(EmissionFixtures.Fake<IStandaloneMethodAnalysisFactory>((_, arguments) =>
        {
            _analyses++;
            Assert.Same(Requests.Request.Metadata, arguments[0]);
            return new StandaloneMethodAnalysis(StageFixtures.Silent<ISettledMethodAnalyzer>(), StageFixtures.Silent<IAnalyzedSitePlanner>(),
                StageFixtures.Silent<IMethodContributionFingerprinter>(), StageFixtures.Silent<IMethodContributionReader>(),
                EmissionFixtures.Fake<IReachableMethodAnalyzer>((_, asked) =>
                {
                    _asked.Add((ReachableMethodRequest)asked[0]!);
                    return _found;
                }), StageFixtures.Silent<IAnsweredDeclarationFinder>(), StageFixtures.Silent<ITypeSwitchBodyFolder>());
        })).Create(Requests.Request, callSites);
}
