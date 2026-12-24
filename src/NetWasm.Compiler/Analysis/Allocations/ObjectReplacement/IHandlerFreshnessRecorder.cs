// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IHandlerFreshnessRecorder
{
    // Adds the state at an offset to what the handler of every region protecting it may start from, and says whether
    // that changed.
    bool Record(CilMethodBody body, ObjectFreshnessStates states, int offset, int[] state);
}
