// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

public interface IExactArrayPushProver
{
    // Whether the instruction pushes an array whose element type is exact. An argument's type is asked for by its index,
    // counting this.
    bool Prove(
        CilInstruction instruction,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType,
        Dictionary<CliTypeIdentity, bool> sealedClasses);
}
