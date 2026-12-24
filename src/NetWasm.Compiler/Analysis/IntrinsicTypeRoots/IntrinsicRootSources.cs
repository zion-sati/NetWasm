// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

// What the intrinsic type roots are planned from: the demands, and the types, handle seeds, allocated types and generic
// Enum.GetValues methods whose part of the plan is wanted.
internal sealed record IntrinsicRootSources(
    RuntimeIntrinsicDemands Demands,
    IReadOnlyList<CliTypeIdentity> Types,
    IReadOnlyList<CliTypeIdentity> Handles,
    IReadOnlyList<CliTypeIdentity> Allocated,
    IReadOnlyList<MethodInstanceModel> EnumValues);
