// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal interface IIntrinsicRequirementReader
{
    // Adds what a runtime intrinsic's lowering needs; the enum metadata it reads.
    ImmutableArray<EnumMetadataRequirement> Read(MethodInstanceModel method, RuntimeIntrinsic intrinsic, ReachabilityRequirements into);
}
