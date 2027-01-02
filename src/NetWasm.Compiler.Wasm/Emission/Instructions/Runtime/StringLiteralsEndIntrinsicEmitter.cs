// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

// String.LiteralsEnd: the address of the end of the last static string.
internal sealed class StringLiteralsEndIntrinsicEmitter(IStaticDataLayout staticData, IAddressInstructionEmitter addresses)
    : IRuntimeIntrinsicEmitter
{
    private readonly IStaticDataLayout _staticData = staticData ?? throw new ArgumentNullException(nameof(staticData));
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        _addresses.Emit(code, _staticData.StringLiteralsEnd);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)request.Local(0, CliValueKind.NativeInt))));
    }
}
