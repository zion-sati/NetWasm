// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Raw;

namespace NetWasm.Compiler.ComponentModel.Tests;

internal static class PlainCoreModuleImports
{
    public static PlainCoreModuleImportValidator Validator() =>
        new(new SystemByteFileReader(), new WasmFunctionImportReader());
}
