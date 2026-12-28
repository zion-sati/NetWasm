// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface ICreatedObjectFieldStores
{
    // Of the instance fields, those no load can find unset in an object the method creates itself
    // (MethodInstanceModel.CreatesOnly): the method stores each before anything else can see the object, and before it loads
    // the field. A constructor it calls on the object sets the fields that constructor's type and its base types declare; one
    // that keeps its object (keeps) lets nothing see it.
    ImmutableHashSet<EntityKey> Stored(ManagedMethodBody method, IReadOnlyCollection<EntityKey> fields, Func<MethodInstanceModel, bool> keeps);
}
