// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GenericCycles;

internal interface IInstantiationGrowthDetector
{
    // Whether the arguments are larger than the earlier ones and built from them, in the parameters that count.
    bool Detect(
        ImmutableArray<CliTypeIdentity> arguments, ImmutableArray<CliTypeIdentity> previous, ImmutableArray<bool>? named);
}
