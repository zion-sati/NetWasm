// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IPureValueReader
{
    // Whether [start, end) only computes numbers from locals, arguments and constants and leaves exactly `pushed`
    // values above what it found, consuming none of those: the kind of the last value it computed, or null. Every
    // caller has ruled out a branch into the range after its first instruction.
    CliValueKind? Read(CilMethodBody body, StackDictionary entryStacks, int start, int end, int pushed);
}
