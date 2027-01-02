// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>A virtual method that some types' objects answer, and the answer of each in the order of their names.</summary>
internal sealed record AnsweredDeclaration(MethodInstanceModel Declaration, ImmutableArray<DispatchTargetModel> Targets);
