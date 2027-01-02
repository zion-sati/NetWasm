// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

// Null Object: the names of a program built without them, which reads a type as its ID, and of a development build,
// which reads every name from the type names file.
internal sealed class UnreadTypeNameReader : IClosedTypeNameReader
{
    public string? Read(TypeNameKind kind, CliTypeIdentity type) => null;
}
