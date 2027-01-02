// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IAcceleratedVectorAnswerReader
{
    // The constant CoreLib's getter of a vector type's IsHardwareAccelerated returns; null for any other method.
    int? Read(MethodInstanceModel method);
}
