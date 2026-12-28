// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IMovedProofCarrier
{
    // The moved body with what the source's proof says of its element accesses.
    CilMethodBody Carry(CilMethodBody source, MovedCode moved);
}
