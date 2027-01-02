// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal enum StructFieldUseKind
{
    // Read in place.
    Read,
    // Written in place, or cleared.
    Written,
    // Its address goes to a call, as the callee's Argument.
    Passed,
    // Its address goes anywhere else, so any later access may be one of it.
    Kept,
}

// What the instruction at Instruction does with an address of a part of the struct in Variable, or with the object there. Callee and Argument are a
// passed address's.
internal readonly record struct StructFieldUse(
    StructFieldUseKind Kind, int Variable, FieldPath Path, int Instruction, MethodInstanceModel? Callee = null, int Argument = 0);
