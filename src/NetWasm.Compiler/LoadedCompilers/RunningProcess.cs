// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.LoadedCompilers;

// A process as it was seen running. Numbers are given again, so its start and its program tell it from a later one.
// A start or a program that is null could not be told: the system may refuse both for a process of another user, or on Windows for
// one with administrator rights.
internal sealed record RunningProcess(int Id, DateTime? Started, string? Program)
{
    // Linux counts the start from a clock that is set right now and then, in whole seconds.
    private static readonly TimeSpan ClockError = TimeSpan.FromSeconds(2);

    public bool Is(RunningProcess other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Id == other.Id && Started is { } start && other.StartedAt(start) && MayHaveProgramOf(other);
    }

    // It is not known to be another one.
    public bool MayBe(RunningProcess other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Id == other.Id && (Started is not { } start || other.Started is null || other.StartedAt(start)) && MayHaveProgramOf(other);
    }

    // For ending it, where a guess is not enough.
    public bool IsCertainly(RunningProcess other) => Is(other) && Program is not null && other.Program is not null;

    public bool StartedAt(DateTime time) => Started is { } start && (start - time).Duration() <= ClockError;

    private bool MayHaveProgramOf(RunningProcess other) => Program is null || other.Program is null || Program == other.Program;
}
