// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// A method a class declares, of exactly that class: a generic instantiation's has its type arguments.
internal interface IDeclaredMethodResolver
{
    MethodInstanceModel Resolve(CliTypeIdentity type, MethodDefinitionModel definition);
}
