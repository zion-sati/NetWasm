// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IObjectCopyReader
{
    // The local whose value the store at the index copies: a load of it right before the store, which nothing else
    // reaches. Null for any other instruction.
    int? Read(ObjectReplacementMethod method, int store);
}
