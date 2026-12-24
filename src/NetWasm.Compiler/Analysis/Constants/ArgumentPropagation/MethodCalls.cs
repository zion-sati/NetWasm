// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// A method's body, its calls and, for each call, the places of the methods it may pass its arguments to.
internal sealed record MethodCalls(ManagedMethodBody Body, ImmutableArray<ConstantCallEvaluation> Calls, int[]?[] Targets);
