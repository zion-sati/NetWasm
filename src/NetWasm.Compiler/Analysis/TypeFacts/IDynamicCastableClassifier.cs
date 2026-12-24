// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

internal interface IDynamicCastableClassifier
{
    // Whether an object of the type, or of a type assignable to it by its own class, answers for interfaces it does not
    // implement: the type implements IDynamicInterfaceCastable.
    bool IsCastable(CliTypeIdentity type);
}
