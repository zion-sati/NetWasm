// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IStoredSourceReader
{
    // The local whose number a store at an index takes, or null where it takes another value.
    int? Read(ImmutableArray<CilInstruction> instructions, int store);
}
