// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class ProcessStarter(CompilerProgram program, IRunningProcessReader processes) : IProcessStarter
{
    private readonly CompilerProgram _program = program ?? throw new ArgumentNullException(nameof(program));
    private readonly IRunningProcessReader _processes = processes ?? throw new ArgumentNullException(nameof(processes));

    public RunningProcess? Start(string argument, string input)
    {
        ArgumentException.ThrowIfNullOrEmpty(argument);
        ArgumentNullException.ThrowIfNull(input);
        // Its output goes nowhere: a build would wait for whoever holds its own open.
        var start = new ProcessStartInfo(_program.Path, [.. _program.Arguments, argument, "-nologo"])
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = _program.WorkingFolder,
        };
#if NET11_0_OR_GREATER
        // There it would get every handle that nwc itself inherited, among them the pipes at whose end the build waits.
        // Elsewhere .NET keeps its own to itself, and has no such list on every system.
        if (OperatingSystem.IsWindows()) start.InheritedHandles = [];
#endif
        try
        {
            using var process = Process.Start(start)!;
            process.StandardInput.Write(input);
            process.StandardInput.Close();
            return _processes.Read(process.Id);
        }
        catch (Exception exception) when (exception is IOException or Win32Exception)
        {
            return null;
        }
    }
}
