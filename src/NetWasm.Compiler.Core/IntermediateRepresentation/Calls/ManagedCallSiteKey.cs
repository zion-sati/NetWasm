// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;

namespace NetWasm.Compiler.Core.IntermediateRepresentation.Calls;

public readonly record struct ManagedCallSiteKey
{
    // Its hash is taken once, when it is made, where the call site is analyzed: the ledger and the emitters look each
    // site up by it, and hashing the caller's name each time was most of the cost.
    private readonly int _hash;

    public ManagedCallSiteKey(ManagedMethodIdentity caller, int instructionOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(instructionOffset);
        Caller = caller;
        InstructionOffset = instructionOffset;
        _hash = HashCode.Combine(caller, instructionOffset);
    }

    public ManagedMethodIdentity Caller { get; }

    public int InstructionOffset { get; }

    public bool Equals(ManagedCallSiteKey other) =>
        _hash == other._hash && InstructionOffset == other.InstructionOffset && Caller == other.Caller;

    public override int GetHashCode() => _hash;
}
