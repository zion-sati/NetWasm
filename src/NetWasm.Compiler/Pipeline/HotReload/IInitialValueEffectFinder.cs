// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IInitialValueEffectFinder
{
    // What an instruction that computes an initial value does or needs beyond the value, or null where that is nothing.
    string? Find(InitialValueCode code, int index, InitialValueScope scope);
}
