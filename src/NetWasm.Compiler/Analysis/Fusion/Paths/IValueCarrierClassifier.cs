// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

internal interface IValueCarrierClassifier
{
    // Whether what the instruction pushes may be one of the values it takes, or an object whose class only they decide.
    bool Carries(CilInstruction instruction);
}
