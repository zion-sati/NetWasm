// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Encoding;

/// <summary>
/// A constant of the code made of the program's numbers: a number, how many there are from another one through it, or a
/// number above a constant lower half. The next compile makes it again from the numbers these have then.
/// </summary>
public sealed record NumberConstant(ProgramNumber Number)
{
    public ProgramNumber? From { get; init; }

    public uint? Lower { get; init; }

    public long Value => (From, Lower) switch
    {
        ({ } from, _) => ValueOf(Number) - ValueOf(from) + 1,
        (_, { } lower) => ValueOf(Number) << 32 | lower,
        _ => ValueOf(Number),
    };

    private static long ValueOf(ProgramNumber number) => (long)number.Value + number.Offset;
}
