// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.FastEdits.Nwc;

internal sealed class NwcRunner : INwcRunner
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public async Task<ImmutableArray<string>?> RunAsync(NwcCommand command, string edit, Func<Task<bool>> mayKeep, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentException.ThrowIfNullOrEmpty(edit);
        ArgumentNullException.ThrowIfNull(mayKeep);
        using var process = Process.Start(StartOf(command, edit))!;
        // It would wait for a reader once the pipe is full.
        var errors = process.StandardError.ReadToEndAsync(CancellationToken.None);
        var isKept = false;
        try
        {
            var lines = Read(await process.StandardOutput.ReadLineAsync(cancellationToken).ConfigureAwait(false));
            if (lines is not null && (isKept = await mayKeep().ConfigureAwait(false))) await process.StandardInput.WriteLineAsync("keep").ConfigureAwait(false);
            // Without the word, the end of its input tells it to drop the edit.
            process.StandardInput.Close();
            var later = await process.StandardOutput.ReadToEndAsync(CancellationToken.None).ConfigureAwait(false);
            // Once it has the word it writes its files, and nothing stops it any more.
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            if (lines is null || isKept && process.ExitCode != 0)
                throw new BuildNeededException($"{Describe(process.ExitCode)} {await errors.ConfigureAwait(false)}".TrimEnd());
            // Only the first line is the answer. The user sees the others, such as one that no compiler stays loaded.
            return isKept ? [.. lines, .. later.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)] : null;
        }
        catch when (!isKept)
        {
            process.Kill();
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private static ProcessStartInfo StartOf(NwcCommand command, string edit)
    {
        var start = new ProcessStartInfo(command.Program, [.. command.Arguments, "-loadpatch+", $"-edit:{edit}"])
        {
            WorkingDirectory = command.Folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
        };
        start.Environment.Clear();
        foreach (var (name, value) in command.Environment) start.Environment.Add(name, value);
        return start;
    }

    // Most often the whole application has to be compiled for it, and then the build says why.
    private static string Describe(int exitCode) => exitCode == EditExitCodes.NotKept
        ? "The compiler cannot add this edit to the running app."
        : $"nwc did not compile the edit (exit code {exitCode}).";

    // Null if it ended without an answer.
    private static ImmutableArray<string>? Read(string? line)
    {
        if (line is null) return null;
        try
        {
            if (JsonSerializer.Deserialize(line, LoadedCompilerJsonContext.Default.LoadedCompilerAnswer) is { Kind: LoadedCompilerAnswerKind.Compiled } answer) return answer.Lines;
        }
        catch (JsonException)
        {
            // Named below.
        }
        throw new BuildNeededException($"nwc answered an edit with '{line}'");
    }
}
