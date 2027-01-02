// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DynamicCasts;

// Whether an instruction's object has already been asked through IDynamicInterfaceCastable, so its cast, store or call
// stays as it is.
internal interface IAskedInstructionClassifier
{
    bool IsAsked(CilInstruction instruction);
}
