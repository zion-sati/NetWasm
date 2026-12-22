// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

internal interface IFieldArgumentUseScanner
{
    // The argument's uses when every one reads it in place, or null.
    ScannedFieldArgument? Scan(FieldArgumentScan scan, int argument, FieldArgument fieldArgument);
}
