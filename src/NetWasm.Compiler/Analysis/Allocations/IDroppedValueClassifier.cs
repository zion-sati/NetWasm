// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations;

internal interface IDroppedValueClassifier
{
    // How many values an instruction whose result is unused still has to drop, or null when it has an effect of its own.
    int? Classify(CilInstruction instruction);
}
