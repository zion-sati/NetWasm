// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Outlining;

internal sealed class WasmOutlineFunctionTypePlanner : IWasmOutlineFunctionTypePlanner
{
    public WasmFunctionType Plan(WasmBody body, WasmFunctionType parent, WasmOutlinePlan plan)
    {
        // A list rather than conditional ImmutableArray spreads: NativeAOT-LLVM, which compiles this compiler for the
        // browser, crashes on those (https://github.com/dotnet/runtimelab/issues/3329).
        List<CliValueKind> results = [];
        if (plan.Returns) results.AddRange(parent.Results);
        results.AddRange(plan.Outputs.Select(output => WasmOutlineLocalKinds.Of(body.Locals[output])!.Value));
        if (plan.ReturnsWay) results.Add(CliValueKind.I4);
        return new WasmFunctionType(
            [.. plan.Inputs.Select(input => input < body.ParameterCount ? parent.Parameters[input] : WasmOutlineLocalKinds.Of(body.Locals[input])!.Value)],
            results.Count == 0 ? CliValueKind.Void : results[0])
        {
            MoreResults = [.. results.Skip(1)],
        };
    }
}
