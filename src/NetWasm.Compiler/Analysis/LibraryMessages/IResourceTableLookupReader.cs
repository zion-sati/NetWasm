// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.LibraryMessages;

internal interface IResourceTableLookupReader
{
    // The type naming the string table whose text for its method's first argument the body returns, under the project's
    // feature switches, when the table has one; null for any other body.
    CliTypeIdentity? Read(CilMethodBody body);
}
