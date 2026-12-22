// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

internal interface IStructMarshallingTypeFinder
{
    // The types Marshal's structure members may be passed, in canonical order.
    ImmutableArray<CliTypeIdentity> Find(IntrinsicRootSources sources);
}
