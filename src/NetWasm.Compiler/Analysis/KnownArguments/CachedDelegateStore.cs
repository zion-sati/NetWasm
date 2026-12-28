// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// The delegate a write stores: its constructor and the method it calls, named in the terms of the field's own type.
internal sealed record CachedDelegateStore(MethodInstanceModel Constructor, MethodInstanceModel Method)
{
    public CachedDelegateStore With(ImmutableArray<CliTypeIdentity> typeArguments, ImmutableArray<CliTypeIdentity> methodArguments) =>
        new(Substitute(Constructor, typeArguments, methodArguments), Substitute(Method, typeArguments, methodArguments));

    public bool IsSameAs(CachedDelegateStore other) =>
        Constructor.CanonicalName == other.Constructor.CanonicalName && Method.CanonicalName == other.Method.CanonicalName;

    private static MethodInstanceModel Substitute(
        MethodInstanceModel method, ImmutableArray<CliTypeIdentity> typeArguments, ImmutableArray<CliTypeIdentity> methodArguments) => method with
        {
            DeclaringType = method.DeclaringType.Substitute(typeArguments, methodArguments),
            MethodArguments = [.. method.MethodArguments.Select(argument => argument.Substitute(typeArguments, methodArguments))],
        };
}
