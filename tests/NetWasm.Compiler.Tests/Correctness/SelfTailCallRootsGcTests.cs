// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A tail call of a method to itself that becomes a loop stores the references it passes to the method's own parameters
// and runs on in the same frame. SelfTailCallCompilationTests' methods do so: each step of Chain, Mixed, Tags and Spans
// allocates while the references it passes, and those its parameters held, are live (a list node over the one before
// it, a string, a struct with a reference field, a span into a string nothing else holds), and that test pins that they
// loop above O0. Here they run with a
// collection before every allocation, and garbage that reuses freed memory after it, so a reference the loop leaves
// without a root reads back wrong; the results are those desktop .NET computes. O0 keeps the calls and runs the same
// code through frames of their own.
public sealed class SelfTailCallRootsGcTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ReferencesALoopedTailCallPassesSurviveCollections(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "SelfTailCallRoots" + optimization,
            SelfTailCallCompilationTests.Namespace,
            SelfTailCallCompilationTests.Source,
            [0, 1, 2, 7])
        {
            ReportAllMismatches = true,
            Optimization = optimization,
            RequiredRuntimeCapabilities = OracleRuntimeCapabilities.GarbageCollection,
            CollectsAtEveryAllocation = true,
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended, Backend: CorpusExecutionBackend.Linked),
        });
}
