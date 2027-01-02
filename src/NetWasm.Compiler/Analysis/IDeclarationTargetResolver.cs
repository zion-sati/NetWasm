// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IDeclarationTargetResolver
{
    // The method that the call runs on an object of the receiver's type. Null where that type has none.
    DispatchTargetModel? Resolve(DispatchDeclaration declaration, CliTypeIdentity receiver);
}
