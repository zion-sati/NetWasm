// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Which trigonometric function of a float a method computes, if it is one the runtime's C library computes for MathF.
internal interface ISingleTrigonometryCallClassifier
{
    SingleTrigonometricFunction? Classify(MethodInstanceModel method);
}
