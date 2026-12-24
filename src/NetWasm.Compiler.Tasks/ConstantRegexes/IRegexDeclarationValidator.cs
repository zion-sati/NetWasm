// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal interface IRegexDeclarationValidator
{
    // Whether .NET's generator accepts the declaration. One it rejects fails the whole compile, so its calls stay as they are.
    bool Accepts(RegexDeclaration declaration);
}
