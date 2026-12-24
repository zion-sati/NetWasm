// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>The type relationships a classifier has classified before and remembers.</summary>
internal interface IRememberedTypeRelationships
{
    // A remembered pair's relationship, exactly what classifying the pair again returns; false for a pair not remembered.
    bool TryRecall(CliTypeIdentity candidate, CliTypeIdentity target, out TypeRelationship relationship);
}
