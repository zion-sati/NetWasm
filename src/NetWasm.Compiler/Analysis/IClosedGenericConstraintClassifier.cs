// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Whether a closed generic instantiation meets its definition's constraints, for a rule that constructs a type only
// where the compile would accept it.
internal interface IClosedGenericConstraintClassifier
{
    bool Satisfies(CliTypeIdentity type);
}
