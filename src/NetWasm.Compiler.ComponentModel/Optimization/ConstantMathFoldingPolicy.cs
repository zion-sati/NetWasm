// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

// Whether MathF.Sin, Cos and Tan of a constant become their values, computed while compiling bit for bit as the
// runtime's C library computes them.
public enum ConstantMathFoldingPolicy
{
    Disabled,
    SingleTrigonometry,
}
