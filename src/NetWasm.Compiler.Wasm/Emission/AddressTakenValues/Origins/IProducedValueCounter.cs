// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

internal interface IProducedValueCounter
{
    // How many values an instruction pushes on the stack.
    int Count(CilInstruction instruction);
}
