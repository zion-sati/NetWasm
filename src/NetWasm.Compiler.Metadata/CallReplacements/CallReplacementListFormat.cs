// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.CallReplacements;

// The list's text: a first line naming the format and its version, then a line for each replacement with these fields
// between tabs: the calling method's assembly, module version and token, the IL offset, and the called method's
// assembly, module version and token. Tokens and offsets are hexadecimal.
internal static class CallReplacementListFormat
{
    public const string Header = "netwasm-call-replacements 1";
    public const char Separator = '\t';
    public const int FieldCount = 7;
}
