// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IJavaScriptExportValidator
{
    /// <summary>
    /// Rejects the first export a host cannot publish: a missing, reserved or repeated name, a signature it has no
    /// type for, or a value that cannot cross into the host's realm.
    /// </summary>
    void Validate(IEnumerable<WorkerJavaScriptExport> exports);
}
