// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Which arm of a branch on a floating-point ordering comparison an if should hold. Such a comparison has no negation
// of its own (!(a > b) also holds when either operand is NaN), so an if that runs its arm where the comparison fails
// negates the comparison's result, and an engine may keep that as a value it tests: Cranelift's x64 code sets, widens
// and tests a byte where it would branch on the comparison's flags, three instructions more, and its arm64 code one.
// An if that holds the arm where the comparison holds, with the other arm in its else or after it, tests the
// comparison alone. bgt, bge, blt and ble take their branch where the comparison holds; their .un forms, which
// emission writes as the opposite comparison negated, where it fails. Equality needs none of this: a != b is the
// negation of a == b, NaN included.
internal static class OrderedComparisonArms
{
    // The longest else-if chain, in links, whose ordering comparisons may each hold the arm where they hold: each
    // nests what follows it in the chain a level, so longer chains stay flat behind the negation, as deep nesting
    // costs Binaryen and engines more than the negations do.
    internal const int MaximumChainLinks = 8;

    internal static bool Nests(int links) => links <= MaximumChainLinks;

    // Whether the block's true arm, the one its branch takes, is where its ordering comparison holds; null when the
    // block does not end in a branch on a floating-point ordering comparison.
    internal static bool? HoldsOnTrueArm(ValidatedControlFlowGraph validated, BasicBlock block)
    {
        var terminator = block.Terminator;
        bool? holds = terminator.Operation switch
        {
            CilOperation.BranchIfGreaterThanSigned or CilOperation.BranchIfGreaterThanOrEqualSigned or
                CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfLessThanOrEqualSigned => true,
            CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or
                CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanOrEqualUnsigned => false,
            _ => null,
        };
        return holds is not null &&
            validated.InstructionEntryStacks.TryGetValue(terminator.Offset, out var stack) &&
            stack is [.., CliValueKind.F4 or CliValueKind.F8]
            ? holds
            : null;
    }
}
