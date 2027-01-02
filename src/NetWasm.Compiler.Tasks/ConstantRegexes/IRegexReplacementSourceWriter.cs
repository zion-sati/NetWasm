// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal interface IRegexReplacementSourceWriter
{
    // The method of the Calls class that a call of the member with the declaration's constants calls instead.
    string Write(RegexMember member, RegexDeclaration declaration);
}
