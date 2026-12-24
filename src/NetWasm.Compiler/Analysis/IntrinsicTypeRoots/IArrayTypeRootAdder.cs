// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

internal interface IArrayTypeRootAdder
{
    // Roots the element's array type as one the program allocates, and the element's box where arrays are read by element.
    void Add(CliTypeIdentity element, RuntimeIntrinsicDemands demands, RuntimeIntrinsicTypeRoots roots);
}
