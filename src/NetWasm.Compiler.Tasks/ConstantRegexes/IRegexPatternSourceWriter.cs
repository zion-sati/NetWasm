// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal interface IRegexPatternSourceWriter
{
    // The members of the Patterns class that declare the regex.
    string Write(RegexDeclaration declaration);
}
