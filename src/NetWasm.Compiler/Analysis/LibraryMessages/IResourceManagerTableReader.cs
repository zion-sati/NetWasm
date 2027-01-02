// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.LibraryMessages;

internal interface IResourceManagerTableReader
{
    // The type naming the string table of the ResourceManager the method returns, when it is the accessor .NET's build
    // generates for a library's strings; null for any other method.
    CliTypeIdentity? Read(MethodInstanceModel accessor);
}
