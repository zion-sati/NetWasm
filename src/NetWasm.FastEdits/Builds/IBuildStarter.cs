// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0
using System.IO;

namespace NetWasm.FastEdits.Builds;

internal interface IBuildStarter
{
    /// <summary>Ends the fast edits of the build before.</summary>
    /// <param name="folder">Of the project's edits.</param>
    /// <param name="output">A file that nwc's step writes. It is deleted if the page has an edit, as the step has to run then.</param>
    /// <returns>What tells this build from others.</returns>
    /// <exception cref="IOException">Nobody can tell that no edit writes the project's files any more. The message says what to do.</exception>
    string Start(string folder, string output);
}
