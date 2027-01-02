// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class KeptProgramObstacleFinderTests
{
    public static TheoryData<string, string?> Builds => new()
    {
        { "plain", null },
        { "hot reload", "a hot-reload build numbers what an edit adds" },
        { "generations", "a collector with generations asks how the program reaches each constructor" },
        { "one generation", null },
        { "split", "code splitting divides the whole program" },
        { "traced", "the diagnostic files describe every method" },
        { "parity", "import parity compares whole programs" },
    };

    [Theory]
    [MemberData(nameof(Builds))]
    public void ABuildThatNeedsTheWholeProgramSaysWhy(string build, string? obstacle)
    {
        var options = EmissionFixtures.Options;
        options = build switch
        {
            "hot reload" => options with { HotReloadAssemblies = ["App"] },
            "generations" => options with { Collector = RuntimeCollector.NetWasmGen },
            "one generation" => options with { Collector = RuntimeCollector.NetWasm },
            "split" => options with { CodeSplitting = true },
            "traced" => options with { DiagnosticTracePath = "trace.json" },
            "parity" => options with { VerifyImportParity = true },
            _ => options,
        };

        Assert.Equal(obstacle, new KeptProgramObstacleFinder().Find(options));
    }

    [Fact]
    public void NeedsOptions() => Assert.Throws<ArgumentNullException>("options", () => new KeptProgramObstacleFinder().Find(null!));
}
