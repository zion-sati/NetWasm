// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.InterfaceMembers;

internal interface IVariantDeclarationReader
{
    // The interface method, then the same method of each other interface the type has that variance converts to its interface.
    IEnumerable<MethodInstanceModel> Read(CliTypeIdentity type, MethodInstanceModel declaration);
}
