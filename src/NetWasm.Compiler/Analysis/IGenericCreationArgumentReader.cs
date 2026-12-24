// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Where a creation call's arguments start, and the generic type with its one or two type arguments.
internal sealed record GenericCreationArguments(int Start, ImmutableArray<CliTypeIdentity> Types);

internal interface IGenericCreationArgumentReader
{
    // The three arguments ending right before the call at the given index, each a constant type (optionally cast to
    // RuntimeType) and the last one possibly null; null when any is anything else.
    GenericCreationArguments? Read(CilInstruction[] operations, int call);
}
