// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;

namespace NetWasm.Runtime.Pack.Materialization;

internal sealed class CommandInvoker(IToolOutputExcerptFormatter excerpts) : ICommandInvoker
{
    private const string BinaryenThreadsVariable = "BINARYEN_CORES";

    private readonly IToolOutputExcerptFormatter _excerpts = excerpts ?? throw new ArgumentNullException(nameof(excerpts));

    public void Invoke(RuntimeCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(command.LogPath))!);
        var startInfo = new ProcessStartInfo
        {
            FileName = command.ExecutablePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in command.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }
        // A thread count the user set for Binaryen stands.
        if (command.MaximumThreads is { } threads &&
            (!startInfo.Environment.TryGetValue(BinaryenThreadsVariable, out var configured) ||
                string.IsNullOrWhiteSpace(configured)))
        {
            startInfo.Environment[BinaryenThreadsVariable] = threads.ToString(CultureInfo.InvariantCulture);
        }

        try
        {
            using var process = Process.Start(startInfo)!;
            var standardOutput = process.StandardOutput.ReadToEndAsync();
            var standardError = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            Task.WaitAll(standardOutput, standardError);
            var output = standardOutput.Result + standardError.Result;
            File.WriteAllText(command.LogPath, output);
            if (process.ExitCode != 0)
            {
                throw new RuntimeToolFailureException(
                    $"A NetWasm runtime tool ('{Path.GetFileName(command.ExecutablePath)}') failed with exit code " +
                    $"{process.ExitCode}; see '{Path.GetFullPath(command.LogPath)}'.{_excerpts.Format(output)}");
            }
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception exception)
        {
            // The cause goes in the message as well, so the error's own line names it (zion-sati/NetWasm#236).
            throw new InvalidOperationException(
                $"A NetWasm runtime tool could not be executed ('{command.ExecutablePath}'): {exception.Message}", exception);
        }
    }
}
