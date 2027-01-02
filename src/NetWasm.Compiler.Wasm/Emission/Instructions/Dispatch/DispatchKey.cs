// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;

/// <summary>What a dispatch compares its key with: a constant of the program, or one of its numbers.</summary>
internal readonly record struct DispatchKey
{
    private DispatchKey(long constant, ProgramNumber? number)
    {
        Constant = constant;
        Number = number;
    }

    // With a number, the lower half of a key that has the number in its upper half.
    public long Constant { get; }

    public ProgramNumber? Number { get; }

    public bool IsUpperHalf { get; private init; }

    public static implicit operator DispatchKey(long constant) => new(constant, null);

    public static implicit operator DispatchKey(ProgramNumber number) => new(0, number);

    public static DispatchKey UpperHalf(ProgramNumber number, uint lower) => new(lower, number) { IsUpperHalf = true };
}
