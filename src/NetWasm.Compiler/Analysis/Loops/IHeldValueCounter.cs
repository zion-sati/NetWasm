// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IHeldValueCounter
{
    // How many values the evaluation stack holds as the instruction at this index starts, or null where nothing reaches it.
    int? Count(CilMethodBody body, int index);
}
