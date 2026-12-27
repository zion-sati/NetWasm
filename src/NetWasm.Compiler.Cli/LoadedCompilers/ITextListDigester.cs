// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface ITextListDigester
{
    // The SHA-256 of the texts, in lower-case hexadecimal digits: another one for any other list.
    string Digest(IEnumerable<string> texts);
}
