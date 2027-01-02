// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class IdleCondition(TimeSpan limit, TimeProvider clock) : IEndingCondition
{
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly long _start = clock.GetTimestamp();

    public string? Reason => string.Create(CultureInfo.InvariantCulture, $"it had no edit for {limit.TotalMinutes} minutes");

    public bool Holds() => _clock.GetElapsedTime(_start) >= limit;
}
