// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

public interface IPushedSlotReader
{
    // What is known of the value the instruction pushes, given the slots before it. An argument's type is asked for by its
    // index, counting this.
    StackSlot Read(
        CilInstruction instruction,
        IReadOnlyList<StackSlot> before,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType,
        Dictionary<CliTypeIdentity, bool> soleElements);
}
