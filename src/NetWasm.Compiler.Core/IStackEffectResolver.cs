// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

// How many values an instruction pops and pushes, or null for one this does not follow. The table's instructions
// answer from CilStackEffects; a call answers from the method it names (MethodSignatureModel.CallStackEffect). Each
// layer keeps its own strategy for a call it cannot name: analysis counts it unknown, emission resolves a token through
// the method repository and fails on a call without a method operand.
public interface IStackEffectResolver
{
    (int Pops, int Pushes)? Resolve(CilInstruction instruction);
}
