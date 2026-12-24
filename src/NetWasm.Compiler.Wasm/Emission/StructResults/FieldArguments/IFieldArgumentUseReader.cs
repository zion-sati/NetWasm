// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

internal interface IFieldArgumentUseReader
{
    // The use of the argument at the index that reads it in place, or null when the use needs the argument in the frame.
    FieldArgumentUses? Read(FieldArgumentScan scan, StructuredBlockDefinition block, int index, FieldArgument fieldArgument);
}
