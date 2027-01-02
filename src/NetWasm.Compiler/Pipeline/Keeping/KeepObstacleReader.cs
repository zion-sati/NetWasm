// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.Keeping;

internal sealed class KeepObstacleReader : IKeepObstacleReader
{
    public string? Read(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception switch
        {
            OutOfMemoryException => "the compiler ran out of memory",
            UnitPlansTooLargeException or IOException or UnauthorizedAccessException => exception.Message,
            _ => null,
        };
    }
}
