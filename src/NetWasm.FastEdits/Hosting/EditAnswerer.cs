// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading.Tasks;
using NetWasm.FastEdits.Edits;

namespace NetWasm.FastEdits.Hosting;

internal sealed class EditAnswerer(IServerWriter server) : IEditReporter
{
    // Also once an error is gone that had stopped an edit.
    private const string Same = "NetWasm: The page has this code already.";

    private readonly IServerWriter _server = server ?? throw new ArgumentNullException(nameof(server));

    public Task ReportAsync(EditResult result, int saves)
    {
        ArgumentNullException.ThrowIfNull(result);
        return _server.WriteAsync(new(
            result.Outcome == EditOutcome.Placed ? AnswerKind.Placed : AnswerKind.Edit,
            NeedsBuild: false,
            result is { Outcome: EditOutcome.Shown, Lines.IsEmpty: true } ? [Same] : result.Lines)
        { Saves = saves });
    }
}
