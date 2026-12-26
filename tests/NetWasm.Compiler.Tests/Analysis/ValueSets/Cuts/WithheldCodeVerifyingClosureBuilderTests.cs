// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ValueSets.Cuts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Cuts;

public sealed class WithheldCodeVerifyingClosureBuilderTests
{
    [Fact]
    public void TheProgramIsVerifiedWithItsRootsAndReturned()
    {
        var (closure, steps) = (new Closure(), new RecordingAnalysisSteps());
        var builder = new WithheldCodeVerifyingClosureBuilder(closure, closure, steps);
        var roots = ReachabilityRoots.Empty with { Methods = [new(new("Values"), 1)] };

        Assert.Same(closure.Program, builder.Build(null, [], roots));
        Assert.Same(closure.Program, builder.Build(null, []));

        Assert.Equal([(closure.Program, roots), (closure.Program, ReachabilityRoots.Empty)], closure.Verified);
        Assert.Equal(["left out code check", "left out code check"], steps.Steps);
    }

    private sealed class Closure : IReachabilityClosureBuilder, IWithheldCodeVerifier
    {
        public ReachableProgram Program { get; } = ValidationTestData.Program();

        public List<(ReachableProgram Program, ReachabilityRoots Roots)> Verified { get; } = [];

        public ReachableProgram Build(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> requestedExports, ReachabilityRoots? roots = null,
            ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null) => Program;

        public void Verify(ReachableProgram program, ReachabilityRoots roots) => Verified.Add((program, roots));
    }
}
