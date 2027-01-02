// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal interface ITextArtifactWriter
{
    // Writes the file unless it holds the text already, so what was built from it stays up to date.
    void Write(string path, string text);
}
