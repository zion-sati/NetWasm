// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;

// A body with each instruction's entry stack and where every stack value came from.
internal sealed record HandlerBody(
    CilMethodBody Body, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> Stacks, StackSlotOrigins Origins);
