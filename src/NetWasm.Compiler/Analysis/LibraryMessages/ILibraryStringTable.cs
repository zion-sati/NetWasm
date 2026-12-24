// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.LibraryMessages;

internal interface ILibraryStringTable
{
    // The text a library's string table, embedded under the type's name, has for the key; null when there is none.
    string? Find(CliTypeIdentity table, string key);
}
