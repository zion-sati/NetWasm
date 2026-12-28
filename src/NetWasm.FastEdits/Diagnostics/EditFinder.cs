// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Diagnostics;

/// <summary>Finds what the C# compiler's own program would print, with the project's analyzers and suppressors.</summary>
internal sealed class EditFinder : IEditFinder
{
    public async Task<EditFindings> FindAsync(GeneratedProject project, Task<EmittedAssembly> emitted, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(emitted);
        var (compilation, analyzers) = (project.Compilation, project.Project.Analyzers);
        // The C# compiler stops after its first stage with an error, and says nothing of what comes later.
        var parsed = compilation.GetParseDiagnostics(cancellationToken);
        if (parsed.Any(IsErrorByItself)) return Show(parsed);
        var declared = compilation.GetDeclarationDiagnostics(cancellationToken);
        if (declared.Any(IsErrorByItself)) return Show([.. parsed, .. project.Diagnostics, .. declared]);
        var found = analyzers.IsEmpty ? null : AnalyzeAsync(project, cancellationToken);
        var written = await emitted.ConfigureAwait(false);
        if (found is null) return Show(project.Diagnostics.Concat(written.Diagnostics));
        var findings = Show(Combine(project.Diagnostics.AddRange(await found.ConfigureAwait(false)), written.Diagnostics));
        // The compiler's own program asks a suppressor before it gives up. Here there is no assembly then, although nothing is wrong.
        if (!findings.HasErrors && written.Assembly.IsEmpty) throw new BuildNeededException("A suppressor takes back a warning that the project treats as an error.");
        return findings;
    }

    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(GeneratedProject project, CancellationToken cancellationToken)
    {
        // The SDK's analyzers keep with this object what they read for the files of the first compilation that came with it, and
        // an edited file would have no configuration.
        var options = new AnalyzerOptions(project.Project.AnalyzerOptions.AdditionalFiles, project.Project.AnalyzerOptions.AnalyzerConfigOptionsProvider);
        return project.Compilation
            .WithAnalyzers(project.Project.Analyzers, new CompilationWithAnalyzersOptions(options, onAnalyzerException: null, concurrentAnalysis: true, logAnalyzerExecutionTime: false))
            .GetAllDiagnosticsAsync(cancellationToken);
    }

    // Some errors show only when the assembly is written.
    private static IEnumerable<Diagnostic> Combine(ImmutableArray<Diagnostic> found, ImmutableArray<Diagnostic> written)
    {
        var known = found.Select(static found => (found.Id, found.Location)).ToHashSet();
        return found.Concat(written.Where(found => IsErrorByItself(found) && !known.Contains((found.Id, found.Location))));
    }

    private static EditFindings Show(IEnumerable<Diagnostic> found) =>
        new([.. found.Where(static found => !found.IsSuppressed && found.Severity >= DiagnosticSeverity.Warning)]);

    // Not a warning that the project made one.
    private static bool IsErrorByItself(Diagnostic found) => found is { Severity: DiagnosticSeverity.Error, DefaultSeverity: DiagnosticSeverity.Error };
}
