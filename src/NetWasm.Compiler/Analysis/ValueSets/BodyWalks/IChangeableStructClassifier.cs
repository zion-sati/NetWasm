// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface IChangeableStructClassifier
{
    // Whether a box of the type may hold a struct a method or an assignment changes in place.
    bool Classify(CliTypeIdentity type);
}
