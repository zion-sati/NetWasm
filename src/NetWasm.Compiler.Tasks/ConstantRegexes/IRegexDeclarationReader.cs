// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal interface IRegexDeclarationReader
{
    // The declaration that does what the call's constants ask for; null for a call that makes no regex of constants.
    RegexDeclaration? Read(RegexMember member, ConstantCall call);
}
