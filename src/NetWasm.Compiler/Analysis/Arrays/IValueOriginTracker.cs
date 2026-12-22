// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IValueOriginTracker
{
    // Updates the origin of each stack slot for one instruction of a block. Copies maps a local to the origin of the
    // value last stored in it, as an inlined call's spilled argument copies index + 1, until either local is stored;
    // it is emptied wherever the stack's origins are lost.
    void Track(CilInstruction instruction, List<ValueOrigin> origins, Dictionary<int, ValueOrigin> copies);
}
