// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface IBodyProofCarrier
{
    // The rewritten body with the proofs that describe the source body's instructions describing its own, which keep the
    // source's offsets; a proof of other instructions stays as it was.
    CilMethodBody Carry(CilMethodBody source, CilMethodBody rewritten);
}
