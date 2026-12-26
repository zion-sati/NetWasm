// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IVectorCallClassifier
{
    // Whether the method works on vectors and all of them hold an element type vectors support. The instance is the one called,
    // null for a method called by its definition.
    bool WorksOnSupportedElements(MethodDefinitionModel method, MethodInstanceModel? instance);
}
