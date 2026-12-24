// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;

internal static class CilStackTypeResolverFactory
{
    public static ICilStackTypeResolver Create(IFieldRepository fields) =>
        new CilStackTypeResolver(new CilStackDepthReader(), new PushedTypeReader(fields), new StackTypeJoiner());
}
