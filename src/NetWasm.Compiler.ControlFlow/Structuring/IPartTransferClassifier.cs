// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Tells whether a transfer between two offsets of a group's protected code leaves its part other than by advancing to
// the next part at its entry.
internal interface IPartTransferClassifier
{
    bool Crosses(int[] partStarts, int from, int to);
}
