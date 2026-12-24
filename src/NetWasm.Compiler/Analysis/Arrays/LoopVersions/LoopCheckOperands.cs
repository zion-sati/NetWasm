// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

// The shapes the compare branches of the checks share.
internal static class LoopCheckOperands
{
    public static bool ComparesInts(LoopCheckCandidate candidate) =>
        candidate.Instruction.Operation is CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanSigned or
            CilOperation.BranchIfGreaterThanOrEqualUnsigned or CilOperation.BranchIfGreaterThanOrEqualSigned &&
        TwoInts(candidate);

    public static bool ComparesUnsignedInts(LoopCheckCandidate candidate) =>
        candidate.Instruction.Operation is CilOperation.BranchIfLessThanUnsigned or
            CilOperation.BranchIfGreaterThanOrEqualUnsigned &&
        TwoInts(candidate);

    // The local read as it is, which a check compares an index with.
    public static int? Length(LoopCheckCandidate candidate) =>
        candidate.Origins[^1] is { Local: { } length, Offset: 0, Constant: false, Length: false, Base: null, Term: null }
            ? length
            : null;

    private static bool TwoInts(LoopCheckCandidate candidate) =>
        candidate.Stack[^1] == CliValueKind.I4 && candidate.Stack[^2] == CliValueKind.I4;
}
