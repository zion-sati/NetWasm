// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IStringLengthCallClassifier
{
    // Whether the instruction calls String.Length, which a literal answers.
    bool Classify(CilInstruction instruction);
}
