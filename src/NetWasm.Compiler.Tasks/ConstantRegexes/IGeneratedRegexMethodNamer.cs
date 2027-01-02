// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal interface IGeneratedRegexMethodNamer
{
    // The method that declares the regex. A name depends on nothing else in the program.
    string Name(RegexDeclaration declaration);

    // The method that a call of the member with the declaration's constants calls instead.
    string Name(RegexMember member, RegexDeclaration declaration);
}
