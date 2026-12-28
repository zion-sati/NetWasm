// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Another resolver's types, but none for a declared type a reference of which may hold an object that is none of it.
internal sealed class RetypedSoleAllocatedTypeResolver(
    ISoleAllocatedTypeResolver inner,
    IRetypedReferenceClassifier retypedReferences) : ISoleAllocatedTypeResolver
{
    private readonly ISoleAllocatedTypeResolver _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IRetypedReferenceClassifier _retypedReferences =
        retypedReferences ?? throw new ArgumentNullException(nameof(retypedReferences));

    public ImmutableArray<CliTypeIdentity?> Resolve(ReachableProgram program, ImmutableArray<CliTypeIdentity> types) =>
        [.. _inner.Resolve(program, types).Zip(types, (sole, type) => sole is not null && _retypedReferences.MayHoldAnother(type) ? null : sole)];
}
