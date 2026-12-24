// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal interface IDeclaredArrayTypeReader
{
    // The type a field load or array creation pushes, as declared; null for other instructions.
    CliTypeIdentity? Read(CilInstruction instruction);
}
