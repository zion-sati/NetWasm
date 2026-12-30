// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.FastEdits.Compilation;

internal interface ISourceLister
{
    // The project with the sources that a build would have now, in the build's order. The same one if none is new.
    LoadedProject List(LoadedProject project, IReadOnlyList<string> named, string ownFolder);
}
