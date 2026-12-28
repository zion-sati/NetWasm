// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

internal abstract record UnsafeAccessorBinding
{
    private UnsafeAccessorBinding()
    {
    }

    // The member of the owner that was looked for by its name, found or not; null when the declaration was enough to answer.
    public AskedMember? Asked { get; init; }

    internal sealed record Constructor(MethodInstanceModel Target) : UnsafeAccessorBinding;
    internal sealed record Method(MethodInstanceModel Target) : UnsafeAccessorBinding;
    internal sealed record Field(FieldInstanceModel Target) : UnsafeAccessorBinding;
    // One of the constructors the runtime gives an array type, taking ArgumentCount int32 arguments.
    internal sealed record ArrayConstructor(CliTypeIdentity ArrayType, int ArgumentCount) : UnsafeAccessorBinding;
    internal sealed record Failure(MethodInstanceModel ExceptionConstructor) : UnsafeAccessorBinding
    {
        // Why the accessor's result is undefined on .NET, when that is what it fails for.
        public string? Undefined { get; init; }

        // The constructor's arguments, in order: each a string (UserString) or an int32 (ConstantI4).
        public ImmutableArray<CilOperand> Arguments { get; init; } = [];
    }
}
