// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>What a step of the early cutoff found, or why the cutoff cannot apply.</summary>
internal readonly struct CutoffFinding<T> where T : class
{
    private readonly T? _value;
    private readonly string? _obstacle;

    private CutoffFinding(T? value, string? obstacle)
    {
        _value = value;
        _obstacle = obstacle;
    }

    public static implicit operator CutoffFinding<T>(T value) => new(value, null);

    public static CutoffFinding<T> Blocked(string obstacle) => new(null, obstacle);

    public bool Holds([NotNullWhen(true)] out T? value, [NotNullWhen(false)] out string? obstacle)
    {
        value = _value;
        obstacle = _obstacle;
        return value is not null;
    }
}
