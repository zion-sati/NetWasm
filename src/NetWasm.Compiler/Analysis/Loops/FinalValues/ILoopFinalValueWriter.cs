// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FinalValues;

internal interface ILoopFinalValueWriter
{
    // The instructions that store the loop's final values, run in its place, with the values from before the
    // loop still there. They use LoopFinalValueWriter.LocalCount new int locals, from firstLocal on.
    List<CilInstruction> Write(LoopFinalValues values, int firstLocal);
}
