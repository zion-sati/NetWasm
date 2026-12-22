// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;

// Resolves the type of each value on the evaluation stack before each instruction of a body, bottom first and null where it
// is unknown; null for a body whose depths cannot be followed.
internal interface ICilStackTypeResolver
{
    IReadOnlyDictionary<int, ImmutableArray<CliTypeIdentity?>>? Resolve(MethodInstanceModel method, CilMethodBody body);
}
