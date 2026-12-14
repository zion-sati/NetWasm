// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeComparisonSiteFinder
{
    // The comparisons of a Type value with typeof(X), for a closed X, that the body makes.
    ImmutableArray<TypeComparisonSite> Find(CilMethodBody body);
}
