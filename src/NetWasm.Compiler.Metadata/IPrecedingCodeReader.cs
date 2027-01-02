// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

internal interface IPrecedingCodeReader
{
    // The code that leads to the instruction at an index: the last instructions before it, without their offsets.
    string Read(CilMethodBody body, int index);
}
