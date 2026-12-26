// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Generations;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>
/// The other side of <see cref="UndecidedConstructorDetector"/>: a method that calls a constructor on an object it does not
/// allocate there tells it that its object may be old, unless it is a constructor that passes its own young object on.
/// The constructor of object stores nothing.
/// </summary>
internal sealed class UndecidedConstructorCallDetector(IInstanceMethodReferenceReader references, IYoungConstructorChainReader chains) : IUndecidedBodyDetector
{
    private readonly IInstanceMethodReferenceReader _references = references ?? throw new ArgumentNullException(nameof(references));
    private readonly IYoungConstructorChainReader _chains = chains ?? throw new ArgumentNullException(nameof(chains));

    public bool Detect(ManagedMethodBody method, ReachableProgram alone, EditedProgram program)
    {
        ArgumentNullException.ThrowIfNull(method);
        var young = _chains.Read(method.Method, method.Body).Select(static chain => chain.Index).ToHashSet();
        return _references.Read(method.Body).Any(reference => !young.Contains(reference.Index) &&
            ConstructorReceivers.IsInstanceConstructor(reference.Target) && reference.Target.DeclaringType.CanonicalName != "primitive:object");
    }
}
