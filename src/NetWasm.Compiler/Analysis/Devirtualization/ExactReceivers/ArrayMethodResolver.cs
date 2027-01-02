// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

// Every array answers IEnumerable, ICollection and IList, which know nothing of its elements' type, with the methods of System.Array.
// They are final, so a callvirt that names one runs that one.
internal sealed class ArrayMethodResolver(IDispatchTargetResolver dispatchTargets) : IArrayMethodResolver
{
    private readonly IDispatchTargetResolver _dispatchTargets = dispatchTargets ?? throw new ArgumentNullException(nameof(dispatchTargets));

    public MethodInstanceModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(receiver);
        return receiver.Shape == CliTypeShape.SzArray &&
            _dispatchTargets.Resolve(declaration, receiver)?.Method is
            { Definition: { HasManagedBody: true, IsStatic: false, IsFinal: true } } implementation &&
            implementation.CanonicalName != declaration.CanonicalName
                ? implementation
                : null;
    }
}
