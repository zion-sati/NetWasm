// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Resolves the starting values of a type whose static constructor needs no run, or null where it needs one.
internal interface IPreinitializedTypeResolver
{
    PreinitializedType? Resolve(EntityKey initializer);
}
