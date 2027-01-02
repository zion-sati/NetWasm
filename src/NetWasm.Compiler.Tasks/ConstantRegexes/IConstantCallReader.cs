// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal interface IConstantCallReader
{
    // The body's calls of the methods, with their constant arguments.
    ImmutableArray<ConstantCall> Read(MetadataReader metadata, MethodBodyBlock body, IReadOnlySet<int> methods);
}
