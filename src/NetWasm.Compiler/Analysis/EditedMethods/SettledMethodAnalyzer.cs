// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>Analyzes the method and reduces it in rounds, as a full compile does its program.</summary>
internal sealed class SettledMethodAnalyzer(
    IReachableMethodAnalyzer analyzer,
    IAnalyzedSitePlanner sites,
    IMethodProgramBuilder programs,
    IReachableProgramReducer reductions,
    IUndecidedBodyDetector undecided,
    IMethodContributionReader contributions) : ISettledMethodAnalyzer
{
    private readonly IReachableMethodAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly IAnalyzedSitePlanner _sites = sites ?? throw new ArgumentNullException(nameof(sites));
    private readonly IMethodProgramBuilder _programs = programs ?? throw new ArgumentNullException(nameof(programs));
    private readonly IReachableProgramReducer _reductions = reductions ?? throw new ArgumentNullException(nameof(reductions));
    private readonly IUndecidedBodyDetector _undecided = undecided ?? throw new ArgumentNullException(nameof(undecided));
    private readonly IMethodContributionReader _contributions = contributions ?? throw new ArgumentNullException(nameof(contributions));

    public SettledMethod Analyze(MethodInstanceModel method, EditedProgram program)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(program);
        var request = new ReachableMethodRequest(method);
        var written = _analyzer.Analyze(request);
        var writtenSites = _sites.Plan([written], program.AllocatedTypes);
        var (settled, settledSites) = (written, writtenSites);
        while (Reduce(settled, settledSites, program) is { } reduced)
        {
            settled = _analyzer.Analyze(request with { RewrittenBody = reduced });
            settledSites = _sites.Plan([settled], program.AllocatedTypes);
        }
        var contribution = Contribution(settled, settledSites);
        return new(written.Body, settled, contribution)
        {
            IsReduced = !ReferenceEquals(settled, written),
            // The receiver flow has seen the body as it was written or as a round left it, as the program's other methods
            // decide, so what the two give the flow must be the same.
            IsUndecided = _undecided.Detect(written.Body, Alone(written, writtenSites, program), program) ||
                Contribution(written with { Contribution = settled.Contribution }, writtenSites) != contribution,
        };
    }

    // The body a round of the reductions leaves, or null where they change nothing.
    private CilMethodBody? Reduce(ReachableMethodAnalysis analysis, AnalyzedSites planned, EditedProgram program) =>
        _reductions.Reduce(Alone(analysis, planned, program), ReachabilityRoots.Empty).Values.SingleOrDefault();

    private ReachableProgram Alone(ReachableMethodAnalysis analysis, AnalyzedSites planned, EditedProgram program) =>
        _programs.Build(analysis.Body, planned, program.AllocatedTypes);

    private InputFingerprint Contribution(ReachableMethodAnalysis analysis, AnalyzedSites planned) =>
        _contributions.Read(analysis, planned.DispatchCallSites.ContainsKey);
}
