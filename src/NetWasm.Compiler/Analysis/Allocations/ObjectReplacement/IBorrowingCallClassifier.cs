// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IBorrowingCallClassifier
{
    // Whether the call has the address it takes as the argument, the receiver being the first, only while it runs, and
    // reaches nothing next to the value there.
    bool Borrows(CilInstruction call, int argument);
}
