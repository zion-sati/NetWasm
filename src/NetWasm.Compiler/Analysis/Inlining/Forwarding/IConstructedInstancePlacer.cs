// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Inlining.Expansion;

namespace NetWasm.Compiler.Analysis.Inlining.Forwarding;

internal interface IConstructedInstancePlacer
{
    // Gives the value type constructed at `construction` its local: the one it is stored to, as Roslyn does for a
    // declaration, or else a fresh one added to the output.
    ConstructedInstance Place(StackSlotProducers producers, int construction, CliTypeIdentity type, InliningOutput output);
}
