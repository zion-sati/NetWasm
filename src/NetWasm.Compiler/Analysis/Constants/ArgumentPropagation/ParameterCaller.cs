// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// A method that calls another: the methods copied into it, and whether each of those calls passes a parameter a value a
// specialization saw.
internal sealed record ParameterCaller(string Method, ImmutableHashSet<string> Inlined, bool PassesSeen);
