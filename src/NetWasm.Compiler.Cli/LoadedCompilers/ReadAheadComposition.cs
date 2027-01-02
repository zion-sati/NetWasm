// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal static class ReadAheadComposition
{
    // Reads the last compile with services made for it alone, as each compile has its own.
    public static HeldCompile? Read(NwcArguments arguments, HeldCompileSlot slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        using var services = new ServiceCollection()
            .AddHeldAssemblies(slot.Assemblies, slot.Assemblies)
            .AddNetWasmCompiler()
            .AddNetWasmCompilerCli(new LineKeepingConsole())
            .AddHeldCompileReader(slot)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        return services.GetRequiredService<IHeldCompileReader>().Read(services.GetRequiredService<ICompileRequestReader>().Read(arguments).Compile);
    }
}
