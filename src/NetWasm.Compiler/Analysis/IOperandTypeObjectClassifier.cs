// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IOperandTypeObjectClassifier
{
    // Whether running the instruction can make the Type object of the type its operand names, or an object whose GetType()
    // makes it.
    bool Classify(CilInstruction instruction);
}
