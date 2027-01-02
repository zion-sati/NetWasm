// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IModuleImportObstacleFinder
{
    // Why the modules the program names to JSHost.ImportAsync may be others than the last compile found, or null.
    string? Find(EditedMethods analyzed, ImmutableArray<string> namingMethods);
}
