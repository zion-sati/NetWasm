// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal interface IAddressedVariableReader
{
    // The local or argument an ldloca or ldarga addresses, with its declared type and how it is loaded and stored.
    // Null for another instruction, a variable of no declared type, and an instance method's `this`, which is already an
    // address.
    (int Index, CliTypeIdentity Type, CilOperation Load, CilOperation Store)? Read(CilMethodBody body, CilInstruction address);
}
