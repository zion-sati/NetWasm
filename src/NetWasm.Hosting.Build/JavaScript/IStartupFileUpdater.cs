// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IStartupFileUpdater
{
    // The list of a page's startup files with other digests for these kinds of files. A kind that it lacks is ignored.
    string Update(string files, ImmutableDictionary<string, string> digests);
}
