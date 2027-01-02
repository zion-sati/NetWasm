// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal interface IGeneratedRegexMethodReader
{
    // The methods the compiled declarations offer to calls, by name.
    IReadOnlyDictionary<string, CallReplacementMethod> Read(string assemblyPath);
}
