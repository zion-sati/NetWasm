// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.LoadedCompilers;

// A process as it was seen running. Numbers are given again, so its start and its program tell it from a later one.
internal sealed record RunningProcess(int Id, DateTime Started, string Program)
{
    // Linux counts the start from a clock that is set right now and then, in whole seconds.
    private static readonly TimeSpan ClockError = TimeSpan.FromSeconds(2);

    public bool Is(RunningProcess other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Id == other.Id && Program == other.Program && StartedAt(other.Started);
    }

    public bool StartedAt(DateTime time) => (Started - time).Duration() <= ClockError;
}
