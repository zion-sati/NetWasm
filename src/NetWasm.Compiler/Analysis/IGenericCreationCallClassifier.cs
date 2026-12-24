// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IGenericCreationCallClassifier
{
    // Whether the call is RuntimeType.CreateInstanceForAnotherGenericParameter, the one with three parameters.
    bool IsCreation(CilInstruction call);
}
