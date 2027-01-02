// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The constructors' walk, with no object at the entry and the step that makes one.
internal sealed class CreatedObjectFieldStores(IConstructorFieldWalk walk, ICreatedObjectStepFactory steps) : ICreatedObjectFieldStores
{
    private readonly IConstructorFieldWalk _walk = walk ?? throw new ArgumentNullException(nameof(walk));
    private readonly ICreatedObjectStepFactory _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public ImmutableHashSet<EntityKey> Stored(ManagedMethodBody method, IReadOnlyCollection<EntityKey> fields,
        Func<MethodInstanceModel, bool> keeps)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(keeps);
        return fields.Count == 0 ? [] : _walk.Walk(method, fields, _steps.Create(fields, keeps), hasObject: false).Stored;
    }
}
