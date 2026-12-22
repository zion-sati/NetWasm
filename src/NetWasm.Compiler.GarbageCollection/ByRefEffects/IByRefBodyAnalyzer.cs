// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// Reads one body's by-ref effects with those of the methods it calls as they are known.
internal interface IByRefBodyAnalyzer
{
    ByRefBodyEffects Analyze(ByRefBodyRequest request);
}
