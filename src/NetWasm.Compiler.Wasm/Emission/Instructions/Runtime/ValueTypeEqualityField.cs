// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

internal readonly record struct ValueTypeEqualityField(
    int Offset,
    CliTypeIdentity Type)
{
    /// <summary>The core library's method that asks the field's own, given its address; null where the value answers.</summary>
    public MethodInstanceModel? Method { get; init; }
}
