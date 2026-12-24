// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Toolchain.Resolution;

internal interface IJavaScriptClosureFileLister
{
    // Every file under a closure's directory, found as it is read; a link in it is an error.
    IEnumerable<string> List(string root);
}
