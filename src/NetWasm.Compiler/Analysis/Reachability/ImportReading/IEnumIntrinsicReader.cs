// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal interface IEnumIntrinsicReader
{
    // Adds the closed enum types an enum intrinsic reads; the metadata of theirs it needs. Nothing for any other.
    ImmutableArray<EnumMetadataRequirement> Read(MethodInstanceModel method, RuntimeIntrinsic intrinsic, ReachabilityRequirements into);
}
