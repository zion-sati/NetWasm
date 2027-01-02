// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

// Names a test can read.
internal sealed class GeneratedRegexNames : IGeneratedRegexMethodNamer
{
    public string Name(RegexDeclaration declaration) => $"P_{declaration.Pattern}_{declaration.HasTimeout}";

    public string Name(RegexMember member, RegexDeclaration declaration) =>
        $"{member.Name.Replace('.', '_')}{member.Parameters.Length}_{declaration.Pattern}";
}
