// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler;

// Compiles with a compiler of its own, as each test wants: the CLI, build tasks
// and browser compiler compose theirs from the same registration.
internal static class NetWasmCompiler
{
    // laneVerifiesImportParity: false for a program whose own shape makes its O0 imports differ, which says why.
    public static CompilationResult Compile(CompilerOptions options, bool laneVerifiesImportParity = true)
    {
        ArgumentNullException.ThrowIfNull(options);
        options = options with
        {
            ReferencePaths = [.. NetWasm.TestInfrastructure.TestAssets.WithFrameworkReferences(options.EntryAssemblyPath, options.ReferencePaths)],
            // The dev-loop levels lane (NETWASM_TEST_OPTIMIZATION O0 or None) proves each program reaches the host
            // imports O1 reaches, as the compiler host does for corpus programs.
            VerifyImportParity = options.VerifyImportParity ||
                (laneVerifiesImportParity && Environment.GetEnvironmentVariable("NETWASM_TEST_OPTIMIZATION") is "O0" or "None"),
            // Every test compile checks what a reduction round carries over against a fresh selection
            // (NETWASM_TEST_VERIFY_ROUND_REUSE=0 times the reuse alone).
            VerifyRoundReuse = Environment.GetEnvironmentVariable("NETWASM_TEST_VERIFY_ROUND_REUSE") != "0",
        };
        // NETWASM_TEST_HOT_RELOAD=1 makes every O0 test compile a hot-reload build of its own program's assembly.
        if (Environment.GetEnvironmentVariable("NETWASM_TEST_HOT_RELOAD") == "1" && options.HotReloadAssemblies.IsEmpty &&
            options.Optimization == FinalWasmOptimization.O0 && !options.CodeSplitting)
        {
            options = options with { HotReloadAssemblies = [Path.GetFileNameWithoutExtension(options.EntryAssemblyPath)] };
        }
        using var services = new ServiceCollection()
            .AddNetWasmCompiler()
            .BuildServiceProvider();
        return Compile(services, options);
    }

    // With a compiler the test composed. Every compile of a test goes through here (CompilerArchitectureTests), so that the audit
    // run audits it: NETWASM_TEST_VALUE_SET_AUDIT=1 compiles every program with the value set audit.
    public static CompilationResult Compile(IServiceProvider services, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        return services.GetRequiredService<INetWasmCompiler>().Compile(options with { ValueSetAudit = options.ValueSetAudit || AuditsValueSets });
    }

    internal static bool AuditsValueSets { get; } = Environment.GetEnvironmentVariable("NETWASM_TEST_VALUE_SET_AUDIT") == "1";
}
