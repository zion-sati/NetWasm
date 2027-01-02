// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal static class ServedCompileComposition
{
    // With a console of its own, whose lines the asking nwc shows. The guard looks before each file is written.
    public static ServedCompileOutcome RunAlone(string[] arguments, IProjectFilesGuard guard, ServedCompile compile)
    {
        var console = new LineKeepingConsole();
        var exitCode = Run(arguments, console, guard, compile);
        return new(exitCode, console.Lines);
    }

    // Runs nwc's own command line, with services made for it alone as a fresh nwc has them. Only the compiler
    // (ServedCompilerSessionFactory) and what writes nwc's files differ.
    public static int Run(string[] arguments, IConsole console, IProjectFilesGuard guard, ServedCompile compile)
    {
        using var services = new ServiceCollection()
            .AddNetWasmCompiler()
            .AddNetWasmCompilerCli(console)
            .AddGuardedArtifacts(guard)
            .AddSingleton<INwcCompilerSessionFactory>(new ServedCompilerSessionFactory(console, guard, compile))
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        return services.GetRequiredService<ICompilerCli>().Run(arguments);
    }
}
