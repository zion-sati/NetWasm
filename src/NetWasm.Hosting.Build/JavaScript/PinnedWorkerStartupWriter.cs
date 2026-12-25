// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

internal sealed class PinnedWorkerStartupWriter : IWorkerStartupWriter
{
    public WorkerStartup Write(WorkerClientEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new("", new StringBuilder().AppendLine("Object.freeze({")
            .Append("      buildFingerprint: ").Append(BrowserHostSource.Json(request.BuildFingerprint)).AppendLine(",")
            .Append("      manifestSha256: ").Append(BrowserHostSource.Json(request.ManifestSha256)).AppendLine(",")
            .Append("    })").ToString());
    }
}
