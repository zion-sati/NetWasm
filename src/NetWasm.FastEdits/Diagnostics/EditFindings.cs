// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace NetWasm.FastEdits.Diagnostics;

/// <summary>The errors and warnings that a build of the same sources prints.</summary>
internal sealed record EditFindings(ImmutableArray<Diagnostic> Shown)
{
    /// <summary>Whether the build would fail. The page then stays as it is.</summary>
    public bool HasErrors => Shown.Any(static found => found.Severity == DiagnosticSeverity.Error);
}
