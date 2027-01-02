// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// Only a process that runs leaves a new number. One that was too large, and that this machine never has free, would keep every other
/// from starting. So a number counts for a day. The time may also be wrong and lie ahead.
/// </summary>
internal sealed class LastMemoryChecker(TimeProvider clock) : ILastMemoryChecker
{
    private static readonly TimeSpan Fresh = TimeSpan.FromDays(1);

    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public bool Check(LastMemory last) => (_clock.GetUtcNow() - last.Written).Duration() < Fresh;
}
