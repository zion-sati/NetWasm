// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LibraryMessages;

internal interface ILookupResultReader
{
    // The string a call of the method with the key returns, under the project's feature switches, when it does nothing
    // else a program could see; null where that is not known.
    string? Read(MethodInstanceModel lookup, string key);
}
