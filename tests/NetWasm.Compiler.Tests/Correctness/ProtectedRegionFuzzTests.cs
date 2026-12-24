// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Random methods of loops and try blocks with every way out of them, against desktop. The last three seeds hold methods
// the compiler once refused to lay out. NETWASM_PROTECTED_REGION_FUZZ_SEED runs another seed.
public sealed class ProtectedRegionFuzzTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(0x1101, FinalWasmOptimization.O0)]
    [InlineData(0xCC0C, FinalWasmOptimization.O1)]
    [InlineData(0xDD0D, FinalWasmOptimization.O3)]
    [InlineData(0xFF0F, FinalWasmOptimization.Oz)]
    public void RandomProtectedRegionsMatchDesktopDotNet(int seed, FinalWasmOptimization optimization)
    {
        var requested = Environment.GetEnvironmentVariable("NETWASM_PROTECTED_REGION_FUZZ_SEED");
        var program = runner.GenerateProtectedRegions(requested is null
            ? seed
            : unchecked((int)uint.Parse(requested, System.Globalization.CultureInfo.InvariantCulture)));

        runner.RunGenerated(program with
        {
            Fixture = program.Fixture with
            {
                Name = program.Fixture.Name + optimization,
                RequiresReactor = true,
                ReportAllMismatches = true,
                ExecuteOptimizedWasm = true,
                Optimization = optimization,
            },
        });
    }
}
