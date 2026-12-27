// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace NetWasm.FastEdits.Diagnostics;

/// <summary>Writes a diagnostic as a build does. One without a place in the sources gets the name of the tool, as MSBuild gives it.</summary>
/// <param name="language">The one the build prints in.</param>
internal sealed class BuildDiagnosticFormatter(CultureInfo language) : IDiagnosticFormatter
{
    private readonly CultureInfo _language = language ?? throw new ArgumentNullException(nameof(language));

    public string Format(Diagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        var text = CSharpDiagnosticFormatter.Instance.Format(diagnostic, _language);
        return diagnostic.Location == Location.None ? "CSC : " + text : text;
    }
}
