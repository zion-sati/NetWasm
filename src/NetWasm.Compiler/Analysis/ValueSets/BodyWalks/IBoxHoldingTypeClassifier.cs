// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface IBoxHoldingTypeClassifier
{
    // Whether a reference of the type may be to a box of a struct.
    bool Classify(CliTypeIdentity type);
}
