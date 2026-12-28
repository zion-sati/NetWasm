// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading.Tasks;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.FastEdits.Edits;

/// <summary>Leaves what this process holds after each edit that the page has. It may be killed before it ends.</summary>
internal sealed class MemoryNotingReporter(IEditReporter reporter, ILastMemoryWriter last, string notePath) : IEditReporter
{
    private readonly IEditReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
    private readonly ILastMemoryWriter _last = last ?? throw new ArgumentNullException(nameof(last));
    private readonly string _notePath = notePath ?? throw new ArgumentNullException(nameof(notePath));

    public async Task ReportAsync(EditResult result, int saves)
    {
        ArgumentNullException.ThrowIfNull(result);
        await _reporter.ReportAsync(result, saves).ConfigureAwait(false);
        if (result.Outcome == EditOutcome.Placed) _last.Write(_notePath);
    }
}
