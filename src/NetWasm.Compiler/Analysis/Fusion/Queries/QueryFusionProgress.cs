// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// Where the fusions of a method's queries are: its body, how many instructions the bodies still to be opened may have
// together, and how many the attempts that gain nothing may still go through.
internal sealed record QueryFusionProgress(CilMethodBody Body, long Work, long Waste);
