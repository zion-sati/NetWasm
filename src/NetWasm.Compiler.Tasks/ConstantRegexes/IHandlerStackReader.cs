// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal interface IHandlerStackReader
{
    // The stack each of the body's handlers and filters starts with, by the offset it starts at.
    IReadOnlyDictionary<int, object?[]> Read(MethodBodyBlock body);
}
