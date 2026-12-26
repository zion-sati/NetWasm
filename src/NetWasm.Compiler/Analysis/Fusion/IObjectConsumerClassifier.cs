// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IObjectConsumerClassifier
{
    // What the instruction at `consumer` does with the object of exactly this type that the one at `load` pushed, or null
    // where it does anything else than ObjectArgumentUseKind names.
    ObjectArgumentUse? Classify(ObjectReplacementMethod method, int load, int consumer, CliTypeIdentity exactType);
}
