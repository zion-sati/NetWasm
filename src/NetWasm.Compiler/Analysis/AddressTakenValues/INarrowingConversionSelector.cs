// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal interface INarrowingConversionSelector
{
    // conv.u1, conv.i1, conv.u2 or conv.i2 for a type stored in fewer bytes than its stack value, as a store through its
    // address truncates the value; null for any other type.
    CilInstruction? Select(CliTypeIdentity type);
}
