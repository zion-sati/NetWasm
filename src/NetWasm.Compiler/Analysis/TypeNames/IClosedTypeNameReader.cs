// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

internal interface IClosedTypeNameReader
{
    // The text .NET returns for a type with no generic parameters in its identity; none where .NET returns null.
    string? Read(TypeNameKind kind, CliTypeIdentity type);
}
