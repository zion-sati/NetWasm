// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

/// <summary>
/// Writes one function body as a <see cref="WasmLoopBodyPlan"/> lays it out: each planned exit as an if arm, each
/// copied test before its else or end, without the instructions a copy replaced. Every other byte is copied as it is,
/// and the locals an exit carries its values through are declared after the body's own.
/// </summary>
public interface IWasmLoopBodyWriter
{
    byte[] Write(
        byte[] coreModule,
        WasmMergeRange body,
        IReadOnlyList<WasmBodyInstruction> instructions,
        WasmFunctionSignature signature,
        WasmLoopBodyPlan plan);
}
