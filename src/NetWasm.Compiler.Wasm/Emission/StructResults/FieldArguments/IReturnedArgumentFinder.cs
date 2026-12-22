// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

internal interface IReturnedArgumentFinder
{
    // The offset of the ret that returns the whole load at the index, past nops, as the block's exit, when the method
    // returns the argument's type in results; or null.
    int? Find(StructuredBlockDefinition block, int index, StructResultShape? returnShape, FieldArgument fieldArgument);
}
