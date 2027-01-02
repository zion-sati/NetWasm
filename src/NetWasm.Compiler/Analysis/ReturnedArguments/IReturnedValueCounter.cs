// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

internal interface IReturnedValueCounter
{
    // How many Wasm results a value of the type takes: none for void; null for one that stays in memory.
    int? Count(CliTypeIdentity type);
}
