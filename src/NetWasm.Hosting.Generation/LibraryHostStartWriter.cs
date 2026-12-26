// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Names the export that initializes a program whose exports JavaScript then calls.</summary>
public sealed class LibraryHostStartWriter : IHostStartWriter
{
    public string Write(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return $"initializeExport: \"cm{request.Interop.TargetLayout.ManagedReferenceSize * 8}p2_initialize\"";
    }
}
