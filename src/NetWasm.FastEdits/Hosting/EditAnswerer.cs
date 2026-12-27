// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading.Tasks;
using NetWasm.FastEdits.Edits;

namespace NetWasm.FastEdits.Hosting;

internal sealed class EditAnswerer(IServerWriter server) : IEditReporter
{
    private readonly IServerWriter _server = server ?? throw new ArgumentNullException(nameof(server));

    public Task ReportAsync(EditResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return _server.WriteAsync(new(AnswerKind.Edit, NeedsBuild: false, result.Lines));
    }
}
