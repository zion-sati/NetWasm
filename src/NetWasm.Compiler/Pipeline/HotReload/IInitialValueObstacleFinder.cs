// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IInitialValueObstacleFinder
{
    // Why a static constructor the C# compiler wrote does more than give the new fields values of their own, or null where it does not.
    string? Find(InitialValueCode constructor, InitialValueScope scope);
}
