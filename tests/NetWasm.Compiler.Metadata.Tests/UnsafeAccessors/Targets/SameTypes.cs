// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets;

// Every type and signature already is what it resolves to.
internal sealed class SameTypes : IMetadataStackTypeResolver
{
    public CliTypeIdentity Resolve(CliTypeIdentity type) => type;

    public CliTypeIdentity Resolve(CliTypeIdentity type, CliGenericContext genericContext) =>
        type.Shape == CliTypeShape.GenericTypeParameter && genericContext.TypeArguments.Length > type.GenericParameterIndex
            ? genericContext.TypeArguments[type.GenericParameterIndex]
            : type;

    public MethodSignatureModel Resolve(MethodSignatureModel signature) => signature;

    public MethodSignatureModel Resolve(MethodSignatureModel signature, CliGenericContext genericContext) => signature;
}
