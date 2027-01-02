// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

public interface IHostStatusLineWriter
{
    /// <summary>
    /// Writes the function of an import that answers with a status. What the body throws becomes the program's JSException.
    /// </summary>
    string Write(ImmutableArray<string> names, string body);
}
