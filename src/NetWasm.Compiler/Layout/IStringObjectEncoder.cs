// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

internal interface IStringObjectEncoder
{
    // The bytes of a string object that stands in static data.
    byte[] Encode(string value, int stringTypeId, WasmTargetLayout target);
}
