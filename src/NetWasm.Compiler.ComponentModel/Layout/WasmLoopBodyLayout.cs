// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

public sealed class WasmLoopBodyLayout(IWasmLoopBodyPlanner planner, IWasmLoopBodyWriter writer) : IWasmLoopBodyLayout
{
    private readonly IWasmLoopBodyPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly IWasmLoopBodyWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    public WasmLoopBodyLayoutResult Lay(
        byte[] coreModule,
        WasmMergeRange body,
        WasmFunctionSignature signature,
        IReadOnlyList<WasmFunctionSignature> types)
    {
        var instructions = new List<WasmBodyInstruction>();
        WasmBodyInstructionReader.Read(coreModule, body, instructions);
        var plan = _planner.Plan(coreModule, instructions, signature, types);
        return new(
            plan.Counts.Changed == 0 ? null : _writer.Write(coreModule, body, instructions, signature, plan),
            plan.Counts);
    }
}
