// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IRuntimeFeatureObstacleFinder
{
    // Why the program needs other parts of the runtime than the last compile's, or null.
    string? Find(KeptCompilation kept, EditedMethodPatch patch);
}
