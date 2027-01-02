// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal interface IRegexMemberReader
{
    // The members of Regex the assembly references that take a pattern, by token.
    IReadOnlyDictionary<int, RegexMember> Read(MetadataReader metadata);
}
