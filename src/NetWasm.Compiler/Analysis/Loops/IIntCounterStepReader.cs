// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IIntCounterStepReader
{
    // The local that code starts by counting up by one, `i = i + 1`. Null for anything else, and for a local that is no int
    // or uint: what a loop's counter is replaced with, or counted in, is an int.
    int? Read(ReadOnlySpan<CilInstruction> code, ImmutableArray<CliTypeIdentity> locals);
}
