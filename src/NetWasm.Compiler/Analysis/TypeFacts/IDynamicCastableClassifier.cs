// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

internal interface IDynamicCastableClassifier
{
    // Whether an object a reference of the type holds can answer for interfaces its class does not implement: the type
    // implements IDynamicInterfaceCastable, or is an interface such an object can be cast to.
    bool IsCastable(CliTypeIdentity type);
}
