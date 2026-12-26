// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IBoundedArrayCreationFinder
{
    // Whether the program reaches code that creates an array with lower bounds, zero or not.
    bool Finds(ReachableProgram program);
}
