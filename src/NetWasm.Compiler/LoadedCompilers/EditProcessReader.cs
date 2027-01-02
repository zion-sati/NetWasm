// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text.Json;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class EditProcessReader(IRunningProcessReader processes) : IEditProcessReader
{
    private const int Longest = 64 << 10;

    private readonly IRunningProcessReader _processes = processes ?? throw new ArgumentNullException(nameof(processes));

    public RunningProcess? Read(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        return Noted(Path.Combine(folder, EditProcessNames.Note)) is { } noted && _processes.Read(noted.Id)?.Is(noted) == true ? noted : null;
    }

    private static RunningProcess? Noted(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return file.Length <= Longest ? JsonSerializer.Deserialize(file, LoadedCompilerJsonContext.Default.RunningProcess) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}
