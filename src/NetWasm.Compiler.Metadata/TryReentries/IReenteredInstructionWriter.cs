// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal interface IReenteredInstructionWriter
{
    // The body's instructions with the entry points among them and every transfer at its new target.
    ImmutableArray<CilInstruction> Write(
        ImmutableArray<CilInstruction> instructions,
        IReadOnlyDictionary<int, TryReentry> reentries,
        TryEntryPlan plan,
        TryEntryPlacement placement);
}
