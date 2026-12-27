// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal static class ServedCompileComposition
{
    // Runs nwc's own command line, with services made for it alone as a fresh nwc has them. Only the compiler
    // (ServedCompilerSessionFactory) and what writes nwc's files differ.
    public static int Run(string[] arguments, IConsole console, ServedCompile compile)
    {
        using var services = new ServiceCollection()
            .AddNetWasmCompiler()
            .AddNetWasmCompilerCli(console)
            .AddGuardedArtifacts(compile.Guard)
            .AddSingleton<INwcCompilerSessionFactory>(new ServedCompilerSessionFactory(console, compile))
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        return services.GetRequiredService<ICompilerCli>().Run(arguments);
    }
}
