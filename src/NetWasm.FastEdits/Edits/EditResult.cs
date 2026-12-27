// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.FastEdits.Edits;

/// <param name="State">For the next edit.</param>
/// <param name="Lines">What a build prints: errors and warnings.</param>
internal sealed record EditResult(SessionState State, EditOutcome Outcome, ImmutableArray<string> Lines);
