// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// Shows the answer as one line of JSON to whoever started this nwc and lets him say "keep" once the page has the edit. Any
/// other word, the end of the input and a silence mean that it does not get it.
/// </summary>
internal sealed class InputVerdict(IConsole console, Func<TextReader> input, TimeSpan limit) : IEditVerdict
{
    public const string Keep = "keep";
    // Less than the loaded compiler waits, so that it has not dropped the edit when it hears that it is kept.
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(110);

    private readonly IConsole _console = console ?? throw new ArgumentNullException(nameof(console));
    private readonly Func<TextReader> _input = input ?? throw new ArgumentNullException(nameof(input));

    public bool Keeps(LoadedCompilerAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        _console.WriteLine(JsonSerializer.Serialize(answer, LoadedCompilerJsonContext.Default.LoadedCompilerAnswer));
        // The console's reader cannot be stopped. It ends with this process.
        var said = Task.Run(() => _input().ReadLine());
        return said.Wait(limit) && said.Result == Keep;
    }
}
