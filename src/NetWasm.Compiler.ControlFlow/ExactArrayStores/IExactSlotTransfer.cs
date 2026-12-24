// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

public interface IExactSlotTransfer
{
    // Applies the instruction to which stack slots hold an array of exact elements, given the depth of the stack after it.
    void Transfer(
        CilInstruction instruction,
        List<bool> exact,
        int after,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType,
        Dictionary<CliTypeIdentity, bool> sealedClasses);
}
