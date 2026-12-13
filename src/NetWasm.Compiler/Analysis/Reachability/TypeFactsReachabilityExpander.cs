// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Analysis.ManagedCallSites;
using NetWasm.Compiler.Analysis.Delegates;

namespace NetWasm.Compiler.Analysis.Reachability;

// Within a closure, the type facts closure only grows until the program reads more facts: each expansion plans only the
// types the closure has gained against the closure planned so far, and adds what that requires. With verification on
// (VerifyRoundReuse), each expansion also plans the closure afresh and fails the compile when the two differ.
internal sealed class TypeFactsReachabilityExpander(
    IRuntimeTypeFactsClosurePlanner typeFactsClosure,
    ITypeIdentityResolver typeIdentities,
    bool verifies = false) : ITypeFactsReachabilityExpander
{
    private readonly IRuntimeTypeFactsClosurePlanner _typeFactsClosure = typeFactsClosure ??
        throw new ArgumentNullException(nameof(typeFactsClosure));
    private readonly ITypeIdentityResolver _typeIdentities = typeIdentities ??
        throw new ArgumentNullException(nameof(typeIdentities));

    public void Expand(ReachabilitySession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.State.RequiresGenericArguments || session.State.RequiresDeclaringTypes || session.State.RequiresGenericDefinitions ||
            session.State.RequiresElementTypes || session.State.RequiresTypeAttributes || session.State.RequiresInterfaces ||
            session.State.RequiresNullableUnderlyingTypes)
        {
            session.State.RequiresTypeFacts = true;
        }
        if (session.State.RequiresTypeFacts)
        {
            AddTypeFactsClosure(session);
        }
    }

    private void AddTypeFactsClosure(ReachabilitySession session)
    {
        var reads = session.TypeFactReads;
        if (session.TypeFactsClosure is not { } known || known.Reads != reads)
            session.TypeFactsClosure = known = new RuntimeTypeFactsClosure(reads);
        ImmutableArray<CliTypeIdentity> seeds =
            [.. session.State.Types.Select(_typeIdentities.GetTypeIdentity), .. session.State.ConstructedTypes];
        var required = _typeFactsClosure.Plan(seeds, known);
        if (verifies && !known.Required.SetEquals(_typeFactsClosure.Plan(seeds, reads)))
        {
            throw new InvalidOperationException(
                "The type facts closure grown across expansions differs from the closure planned afresh.");
        }
        // A pointer or function pointer type in the closure is a generic argument or an element GetElementType can
        // return; either query needs its own identity in the type table.
        var retainElementModifiers = session.State.RequiresGenericArguments || session.State.RequiresElementTypes;
        foreach (var type in required)
        {
            session.AddRuntimeType(type);
            session.AddConstructedType(type, retainElementModifierIdentity: retainElementModifiers);
        }
    }
}
