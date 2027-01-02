// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;

namespace NetWasm.Compiler.ProgramCopies;

/// <summary>The name of a copy's folder, a program's digest or a random number, or of a file that is still being written there.</summary>
internal readonly record struct CopyName(string Value)
{
    public const int Length = 32;
    public const string Unfinished = ".part";

    private static readonly SearchValues<char> Digits = SearchValues.Create("0123456789abcdef");

    public bool IsFolder => IsNumber(Value);

    public bool IsUnfinished => Value.EndsWith(Unfinished, StringComparison.Ordinal) && IsNumber(Value.AsSpan(0, Value.Length - Unfinished.Length));

    private static bool IsNumber(ReadOnlySpan<char> name) => name.Length == Length && !name.ContainsAnyExcept(Digits);
}
