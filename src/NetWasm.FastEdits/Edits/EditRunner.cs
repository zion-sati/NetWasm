// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Diagnostics;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Rewriting;

namespace NetWasm.FastEdits.Edits;

/// <summary>
/// Takes an edit from the files to the page. What was compiled is placed only if the files are still the same then, and only
/// without an error. An error or a need for a build counts only then too: a program that saves a file may have emptied it first.
/// </summary>
internal sealed class EditRunner(
    IInputChecker inputs,
    ISourceRefresher sources,
    IEditStarter starter,
    IQuickRewriter rewriter,
    ILibraryChecker libraries,
    IEditHandOver handOver,
    IDiagnosticFormatter formatter) : IEditRunner
{
    private readonly IInputChecker _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
    private readonly ISourceRefresher _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly IEditStarter _starter = starter ?? throw new ArgumentNullException(nameof(starter));
    private readonly IQuickRewriter _rewriter = rewriter ?? throw new ArgumentNullException(nameof(rewriter));
    private readonly ILibraryChecker _libraries = libraries ?? throw new ArgumentNullException(nameof(libraries));
    private readonly IEditHandOver _handOver = handOver ?? throw new ArgumentNullException(nameof(handOver));
    private readonly IDiagnosticFormatter _formatter = formatter ?? throw new ArgumentNullException(nameof(formatter));

    public async Task<EditResult> RunAsync(SessionState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        while (true)
        {
            _inputs.Check(state.Inputs);
            var read = _sources.Refresh(state.Sources, cancellationToken);
            if (ReferenceEquals(read.Project, state.Sources.Project)) return new(state with { Sources = read }, EditOutcome.Nothing, []);
            if (await TryAsync(state, read, cancellationToken).ConfigureAwait(false) is { } result) return result;
        }
    }

    // Null if a file changed meanwhile.
    private async Task<EditResult?> TryAsync(SessionState state, ProjectSources read, CancellationToken cancellationToken)
    {
        var edit = await _starter.StartAsync(read, cancellationToken).ConfigureAwait(false);
        var now = state with { Sources = edit.Sources };
        if (edit.Output.Assembly.IsEmpty || edit.Output.Assembly.AsSpan().SequenceEqual(state.Shown.Assembly.AsSpan()))
        {
            var found = await edit.Findings.ConfigureAwait(false);
            if (IsChanged()) return null;
            if (edit.Output.Assembly.IsEmpty && !found.HasErrors) throw new BuildNeededException("The C# compiler gave neither an assembly nor an error.");
            return new(now, found.HasErrors ? EditOutcome.Held : EditOutcome.Shown, Lines(found));
        }
        var findings = new EditFindings([]);
        var isChanged = false;
        try
        {
            // Without a step after the C# compiler its output is the program, whatever changed in it.
            var program = state.XamlTask is null ? edit.Output : _rewriter.Rewrite(state.Built, edit.Output);
            _libraries.Check(state.Built.Result, program);
            var printed = await _handOver.HandOverAsync(state.Build, program, MayPlaceAsync, cancellationToken).ConfigureAwait(false);
            if (isChanged) return null;
            return printed is { } lines
                ? new(now with { Shown = edit.Output }, EditOutcome.Placed, [.. Lines(findings), .. lines])
                : new(now, EditOutcome.Held, Lines(findings));
        }
        catch (BuildNeededException)
        {
            // A build would find the same error and fail, and leave the session without fast edits.
            findings = await edit.Findings.ConfigureAwait(false);
            if (IsChanged()) return null;
            if (!findings.HasErrors) throw;
            return new(now, EditOutcome.Held, Lines(findings));
        }

        async Task<bool> MayPlaceAsync()
        {
            findings = await edit.Findings.ConfigureAwait(false);
            // The files come last, since the analyzers take their time.
            isChanged = IsChanged();
            return !isChanged && !findings.HasErrors;
        }

        bool IsChanged()
        {
            try
            {
                _inputs.Check(state.Inputs);
                var again = _sources.Refresh(edit.Sources, cancellationToken);
                now = state with { Sources = again };
                return !ReferenceEquals(again.Project, edit.Sources.Project);
            }
            catch (BuildNeededException)
            {
                // The next round says so.
                return true;
            }
        }
    }

    private ImmutableArray<string> Lines(EditFindings findings) => [.. findings.Shown.Select(_formatter.Format)];
}
