// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface IFieldUseRecorder
{
    // Records that the walk's block uses the field. False for one of a type the analysis does not follow.
    bool Record(ValueWalk walk, ValueField field);
}
