// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// Integers and, where the analysis follows them, object references.
internal sealed class CarriedSlotClassifier(bool followsReferences) : ICarriedSlotClassifier
{
    public bool Classify(CliValueKind kind) => kind == CliValueKind.I4 || kind == CliValueKind.ManagedReference && followsReferences;
}
