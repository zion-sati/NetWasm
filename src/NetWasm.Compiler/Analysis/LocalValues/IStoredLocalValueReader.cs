// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

internal interface IStoredLocalValueReader
{
    // What the store of a local at index stores, where code, instructions of method that run one after the other, shows it.
    StoredLocalValue? Read(LocalMethod method, ImmutableArray<CilInstruction> code, int index);
}
