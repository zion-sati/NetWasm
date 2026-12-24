// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IInstanceConstructorFieldStores
{
    // Of the instance fields of the constructor's type and its base types, those no load can find unset once this
    // constructor ran: the constructor stores each field of its own type on every path to a normal return before
    // anything else can see the object, and before it loads the field; a base type's field is set once the base
    // constructor returns, and before that nothing may see the object or load the field. A field a chained constructor
    // of the same type sets (chained: null where it sets none) is set once that call returns. A base or chained
    // constructor that keeps its object (keeps) lets nothing see it.
    ImmutableHashSet<EntityKey> Stored(ManagedMethodBody constructor, IReadOnlyCollection<EntityKey> fields,
        Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained, Func<MethodInstanceModel, bool> keeps);
}

internal interface IConstructorObjectKeeping
{
    // Whether the instance constructor lets nothing see its object before it returns: it hands the object to no call but
    // a base or chained constructor call that keeps it too (keeps), and stores it nowhere. A derived constructor that
    // calls it loses no field to it.
    bool Keeps(ManagedMethodBody constructor, Func<MethodInstanceModel, bool> keeps);
}

internal interface IClassConstructorFieldStores
{
    // Of the static fields of the class constructor's type, those it stores on every path to a normal return before it
    // runs any other code (a call, newobj, an access to another type's statics, which runs that type's class
    // constructor, or an instruction whose effect is not known) and before it loads them.
    ImmutableHashSet<EntityKey> StoredFirst(ManagedMethodBody classConstructor, IReadOnlyCollection<EntityKey> fields);
}

internal sealed class InstanceConstructorFieldStores(IInstanceConstructorFieldFlow flow) : IInstanceConstructorFieldStores
{
    private readonly IInstanceConstructorFieldFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));

    public ImmutableHashSet<EntityKey> Stored(ManagedMethodBody constructor, IReadOnlyCollection<EntityKey> fields,
        Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained, Func<MethodInstanceModel, bool> keeps)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(chained);
        ArgumentNullException.ThrowIfNull(keeps);
        return fields.Count == 0 ? [] : _flow.Follow(constructor, fields, chained, keeps).Stored;
    }
}

internal sealed class ConstructorObjectKeeping(IInstanceConstructorFieldFlow flow) : IConstructorObjectKeeping
{
    private readonly IInstanceConstructorFieldFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));

    public bool Keeps(ManagedMethodBody constructor, Func<MethodInstanceModel, bool> keeps)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        ArgumentNullException.ThrowIfNull(keeps);
        return !_flow.Follow(constructor, [], static _ => null, keeps).Escaped;
    }
}

// The walk with the class constructor's step.
internal sealed class ClassConstructorFieldStores(IConstructorFieldWalk walk, IConstructorInstructionStep step) : IClassConstructorFieldStores
{
    private readonly IConstructorFieldWalk _walk = walk ?? throw new ArgumentNullException(nameof(walk));
    private readonly IConstructorInstructionStep _step = step ?? throw new ArgumentNullException(nameof(step));

    public ImmutableHashSet<EntityKey> StoredFirst(ManagedMethodBody classConstructor, IReadOnlyCollection<EntityKey> fields)
    {
        ArgumentNullException.ThrowIfNull(classConstructor);
        ArgumentNullException.ThrowIfNull(fields);
        return _walk.Walk(classConstructor, fields, _step).Stored;
    }
}
