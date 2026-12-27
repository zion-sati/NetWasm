// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// Starts one where it can. The build has succeeded by then, and the next edit compiles without one too, so whatever goes wrong
/// is told and fails nothing.
/// </summary>
internal sealed class OptionalLoadedCompilerStarter(ILoadedCompilerStarter starter, IConsole console) : ILoadedCompilerStarter
{
    private readonly ILoadedCompilerStarter _starter = starter ?? throw new ArgumentNullException(nameof(starter));
    private readonly IConsole _console = console ?? throw new ArgumentNullException(nameof(console));

    public void Start(NwcArguments arguments, string notePath, string serverPath)
    {
        try
        {
            _starter.Start(arguments, notePath, serverPath);
        }
#pragma warning disable CA1031 // No error in it may fail a build that has succeeded.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            _console.WriteLine($"NetWasm: No compiler stays loaded for the next edit: {exception.Message}");
        }
    }
}
