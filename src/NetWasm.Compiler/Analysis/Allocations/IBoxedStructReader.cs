// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations;

internal interface IBoxedStructReader
{
    // The struct type the instruction makes a box of, or null where it makes none: a box of a nullable may be null.
    CliTypeIdentity? Read(CilInstruction instruction);
}
