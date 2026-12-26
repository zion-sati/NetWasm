// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// A parameter a call passes a value that no specialization of the method saw, what says so, the callers with a call that did
// not pass a value one saw, and the callers whose calls all did, each with the methods copied into it by then.
internal sealed record BrokenReliance(string Method, int Parameter, ImmutableHashSet<string> Passers,
    ImmutableDictionary<string, ImmutableHashSet<string>> OtherCallers, string Text);
