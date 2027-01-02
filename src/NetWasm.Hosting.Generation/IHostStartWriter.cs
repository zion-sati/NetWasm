// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

/// <summary>Writes the property of a generated program that its host starts it with.</summary>
public interface IHostStartWriter
{
    string Write(JavaScriptHostRequest request);

    /// <summary>The helpers that what <see cref="Write"/> writes calls.</summary>
    ImmutableArray<HostHelper> FindHelpers(JavaScriptHostRequest request) => [];
}
