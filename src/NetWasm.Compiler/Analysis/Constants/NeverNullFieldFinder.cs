// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface INeverNullFieldFinder
{
    // The reference fields (by definition) that hold no null wherever the program can load them.
    ImmutableHashSet<EntityKey> Find(ReachableProgram program);
}

// The fields every load of which gives a reference that is not null: List<T>._items, which every constructor sets to the
// shared empty array or a new one and every store replaces with a new one. A field is one when
// - it holds a reference, only IL writes it and nothing takes its address (ldflda, ldsflda: so no Interlocked exchange,
//   no ref passed on, no UnsafeAccessor's ref), and reflection has no descriptor of it to set it through;
// - an instance field: IL alone builds the objects of its type and every type derived from it (IInstanceFieldDefaults:
//   automatic layout, not the strings, type objects, exceptions, delegates and tasks the compiler or runtime builds, nor
//   a field the runtime writes; IBuiltWithoutILBaseTypes: nor a base type of theirs), none of them is made without a
//   constructor (UninitializedObjectTypes) or finalized (a finalizer can see an object whose constructor threw), and no
//   load can find it unset once any reachable constructor of its type or a type derived from it ran
//   (IInstanceConstructorFieldStores, chained constructors to a fixed point); its type has a reachable constructor;
// - a static field: no runtime writer, and every class constructor of its type stores it before running any other code
//   and before loading it;
// - and every store of it the program makes stores a reference that is not null (NonNullValueFlow, which records every
//   stfld and stsfld it reads; one it records none for fails), which may need calls that return no null
//   (NonNullReturnFinder) and other such fields: the greatest set of fields whose stores need only fields in the set.
// The tests run in that order, each over what the last kept: the candidates (INeverNullFieldCandidateFinder), those
// the constructors leave set (IInitializedFieldFinder), then those every store fills (INonNullStoredFieldFinder).
internal sealed class NeverNullFieldFinder(
    INeverNullFieldCandidateFinder candidates,
    IInitializedFieldFinder initialized,
    INonNullStoredFieldFinder stored) : INeverNullFieldFinder
{
    private readonly INeverNullFieldCandidateFinder _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
    private readonly IInitializedFieldFinder _initialized = initialized ?? throw new ArgumentNullException(nameof(initialized));
    private readonly INonNullStoredFieldFinder _stored = stored ?? throw new ArgumentNullException(nameof(stored));

    public ImmutableHashSet<EntityKey> Find(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(static body => body.Method.CanonicalName).ToArray();
        var candidates = _candidates.Find(program, bodies);
        if (candidates.Count == 0) return [];
        var initialized = _initialized.Find(bodies, candidates);
        if (initialized.Count == 0) return [];
        return _stored.Find(program, bodies, initialized);
    }
}
