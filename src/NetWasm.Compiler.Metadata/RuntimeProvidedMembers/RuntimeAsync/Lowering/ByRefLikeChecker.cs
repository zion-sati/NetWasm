// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class ByRefLikeChecker : IByRefLikeChecker
{
    private readonly ITypeDefinitionResolver _definitions;

    public ByRefLikeChecker(ITypeDefinitionResolver definitions)
    {
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    }

    public bool Check(CliTypeIdentity type) =>
        type.IsValueType && type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation &&
        _definitions.ResolveTypeIdentity(type).IsByRefLike;
}
