// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface ICarriedSlotClassifier
{
    // Whether a block's entry stack carries values the analysis follows in a slot of the kind.
    bool Classify(CliValueKind kind);
}
