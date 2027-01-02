// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Where one call's reference comes from: its callee, by canonical name, or the targets of its dispatch site, by key
// (default where they are not all known, NonNullCalls.Targets).
internal readonly record struct ReferenceCallSource(string? Callee, string? Site, ImmutableArray<DispatchTargetModel> Targets);

// Where the results of a body's calls that return a reference come from. Beside the body itself, this is all of the
// program that the flow of its references reads (NonNullValueFlow), so while it stays the same, so does the flow.
internal sealed record ReferenceCallSources(ImmutableArray<ReferenceCallSource> Calls);
