// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Browser.Hosts;

/// <summary>The names of the app's exports, where the host's helpers are, and whether the app uses files.</summary>
internal sealed record BrowserHostEntry(ImmutableArray<string> Exports, string HelperFolder, bool MountsFiles);

internal interface IBrowserHostEntryWriter
{
    /// <summary>Writes what follows the generated program in one JavaScript module and exports its <c>createHost</c>.</summary>
    string Write(BrowserHostEntry entry);
}
