// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface ISlotArrayElementTypeReader
{
    // The element type of the array type the local or argument an ldloc or ldarg reads is declared with, past
    // modifiers: a closed type other than a pointer. Null for any other declared type or instruction.
    CliTypeIdentity? Read(CilMethodBody body, CilInstruction load);
}
