// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;

// The hole the instruction appends, where it formats a primitive integer; null for any other instruction.
internal interface IIntegerHoleReader
{
    IntegerHole? Read(CilInstruction instruction);
}
