// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

internal interface IYoungStoreProver
{
    // Whether the instruction is a store a collector with generations need not be told of, given the values followed on
    // the stack.
    bool Prove(CilInstruction instruction, IReadOnlyList<YoungValue> stack);
}
