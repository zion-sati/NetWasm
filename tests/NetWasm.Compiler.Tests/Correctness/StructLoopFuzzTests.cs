// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Random loops over a struct whose fields change without being named, against desktop: in a call that throws into a handler
// in the loop, and through the address of another field. NETWASM_STRUCT_LOOP_FUZZ_SEED runs another seed.
public sealed class StructLoopFuzzTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(1, FinalWasmOptimization.O3)]
    [InlineData(2, FinalWasmOptimization.O1)]
    [InlineData(3, FinalWasmOptimization.O0)]
    [InlineData(4, FinalWasmOptimization.Oz)]
    public void RandomStructLoopsMatchDesktopDotNet(int seed, FinalWasmOptimization optimization)
    {
        var requested = Environment.GetEnvironmentVariable("NETWASM_STRUCT_LOOP_FUZZ_SEED");
        var program = runner.GenerateStructLoops(requested is null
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
