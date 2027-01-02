// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal interface IRegexCallReplacementReader
{
    // What each of the assemblies' constant regex calls calls instead in the assembly of compiled declarations.
    ImmutableArray<CallReplacement> Read(IEnumerable<string> assemblyPaths, string generatedAssemblyPath);
}
