// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

/// <summary>Writes the Type object of a type as it lies in memory.</summary>
internal interface ITypeObjectEncoder
{
    // The facade is the class every Type object is of.
    byte[] Encode(ObjectLayout facade, int typeId, WasmTargetLayout target);
}
