// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>Tells why the last loaded compiler ended before another one starts. The build that comes then takes longer, and the user sees why.</summary>
internal sealed class TellingLoadedCompilerStarter(ILoadedCompilerStarter starter, IEndReasonTaker reasons, IConsole console) : ILoadedCompilerStarter
{
    private readonly ILoadedCompilerStarter _starter = starter ?? throw new ArgumentNullException(nameof(starter));
    private readonly IEndReasonTaker _reasons = reasons ?? throw new ArgumentNullException(nameof(reasons));
    private readonly IConsole _console = console ?? throw new ArgumentNullException(nameof(console));

    public void Start(NwcArguments arguments, string notePath, string serverPath)
    {
        if (_reasons.Take(notePath) is { } reason)
            _console.WriteLine($"NetWasm: The compiler that stayed loaded for the next edit had ended: {reason.Line}{(reason.Details is null ? "" : $" (more in {reason.Details})")}");
        _starter.Start(arguments, notePath, serverPath);
    }
}
