// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal interface IConstructedLocalStoreFolder
{
    // The body with each new value stored through a local's address stored to the local, or the body itself; entryStacks
    // has the stack before each instruction, by its offset.
    CilMethodBody Fold(CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> entryStacks);
}
