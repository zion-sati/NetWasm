// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Support;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

// DispatchMissRuntime.Report calls the runtime's report_dispatch_miss, which writes the stop's one line to standard
// error; the module imports it only when the program can reach a dispatch miss (IncludeDispatchMissReport).
internal sealed class ReportDispatchMissIntrinsicEmitter(IRuntimeImportResolver runtimeImports) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code) =>
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
                RuntimeImportSymbol.ReportDispatchMiss,
                request.Instruction.Target.RuntimeImportSelection))));
}
