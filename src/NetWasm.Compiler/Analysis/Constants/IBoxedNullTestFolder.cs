// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IBoxedNullTestFolder
{
    // Answers the null test that starts at the test index, of the object the box at the box index gives, without the
    // box, and puts the instructions that do so in rewritten by their offsets. False, with nothing changed, where no
    // null test starts there.
    bool TryFold(
        ImmutableArray<CilInstruction> operations,
        int box,
        int test,
        BoxPresence presence,
        IDictionary<int, CilInstruction> rewritten);
}
