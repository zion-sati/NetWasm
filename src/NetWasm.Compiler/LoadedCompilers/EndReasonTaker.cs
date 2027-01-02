// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class EndReasonTaker : IEndReasonTaker
{
    public EndReason? Take(string notePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(notePath);
        var told = EndReasonPath.ToldOf(notePath);
        try
        {
            File.Move(EndReasonPath.Of(notePath), told, overwrite: true);
            using var lines = File.OpenText(told);
            return lines.ReadLine() is { Length: > 0 } line ? new(line, lines.Peek() < 0 ? null : told) : null;
        }
        // Most often there is none.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
