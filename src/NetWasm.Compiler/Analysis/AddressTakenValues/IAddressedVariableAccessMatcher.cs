// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// Which accesses through a local's or argument's address read or write exactly its value, for the variables of one
// family: each matcher takes the stack kinds of its family, which no other matcher takes.
internal interface IAddressedVariableAccessMatcher
{
    ImmutableArray<CliValueKind> Kinds { get; }

    // The access as a load or store of the variable's whole value, or null when it is not one. The access is an
    // ldobj, stobj, initobj, ldfld or stfld through the variable's address.
    WholeVariableAccess? Match(CilInstruction access, CliTypeIdentity variable);
}

// An access through a variable's address that loads or stores exactly the variable's value. An initobj's Zero is the
// variable's zero, which its folded store stores; a load or store has none.
internal sealed record WholeVariableAccess((CilOperation Operation, CilOperand Operand)? Zero)
{
    // A load or store of the variable's value.
    public static WholeVariableAccess Value { get; } = new(Zero: null);
}
