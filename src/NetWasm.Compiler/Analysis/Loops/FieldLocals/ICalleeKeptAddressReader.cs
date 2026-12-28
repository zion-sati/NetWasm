// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface ICalleeKeptAddressReader
{
    // Whether something may still reach the object, or the struct by its address, that the callee takes as the argument once
    // the callee has returned, or the callee itself may reach past what the argument addresses.
    bool Keeps(MethodInstanceModel callee, int argument);
}
