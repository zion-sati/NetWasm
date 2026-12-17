// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

// What an UnsafeAccessorTypeAttribute name denotes: a type, or the exception the CLR throws at the call instead.
internal sealed record UnsafeAccessorNamedType
{
    public UnsafeAccessorNamedType(CliTypeIdentity type) => Type = type ?? throw new ArgumentNullException(nameof(type));

    private UnsafeAccessorNamedType(UnsafeAccessorFailure failure) => Failure = failure;

    public CliTypeIdentity? Type { get; }

    public UnsafeAccessorFailure? Failure { get; }

    public static UnsafeAccessorNamedType Fails(UnsafeAccessorFailure failure) => new(failure);
}
