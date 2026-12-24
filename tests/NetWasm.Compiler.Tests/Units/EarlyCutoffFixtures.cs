// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Units;

// The compile inputs the early cutoff tests compare: one assembly whose one body, token 0x06000001, has a fingerprint.
internal static class EarlyCutoffFixtures
{
    public static readonly InputFingerprint Shape = new(1, 1);

    public static CompilationInputs Inputs(ulong body, ulong? contribution = null) =>
        new([new("App", new(body, body), new(Shape, Bodies(body)))])
        {
            Contributions = contribution is { } value
                ? new Dictionary<string, MethodContributionRecord>
                {
                    ["M"] = new("App", 0x06000001, new(value, value)),
                }.ToFrozenDictionary()
                : FrozenDictionary<string, MethodContributionRecord>.Empty,
        };

    public static FrozenDictionary<int, InputFingerprint> Bodies(ulong body) =>
        new Dictionary<int, InputFingerprint> { [0x06000001] = new(body, body) }.ToFrozenDictionary();

    public static CompilationInputObservation Observation(
        CompilationInputs before, CompilationInputs after, bool methodLocalAnalysis = true) =>
        new("units", before, after, new CompilationInputComparer(new AssemblyInputComparer()).Compare(before, after))
        {
            MethodLocalAnalysis = methodLocalAnalysis,
        };

    public static MethodContributionRecord Record(int token, ulong fingerprint) =>
        new("App", token, new(fingerprint, fingerprint));
}
