// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

internal interface IMadeObjectReader
{
    // The objects the body makes that can be replaced: the index of each, its line and its class.
    ImmutableArray<MadeObject> Read(CilMethodBody body);
}
