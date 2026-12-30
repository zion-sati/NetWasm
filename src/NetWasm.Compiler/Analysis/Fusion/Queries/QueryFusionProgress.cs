// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// Where the fusions of a method's queries are: its body, how often calls of each line were opened, and how many
// instructions the bodies still to be opened may have together.
internal sealed record QueryFusionProgress(CilMethodBody Body, ImmutableDictionary<int, int> Openings, long Work);
