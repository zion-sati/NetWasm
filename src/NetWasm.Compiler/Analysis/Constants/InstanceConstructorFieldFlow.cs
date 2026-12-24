// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IInstanceConstructorFieldFlow
{
    // Reads the instance constructor forward from its entry: of the fields, those it stores on every path to a normal
    // return before anything else can see its object and before it loads them, and whether its object may be seen on
    // some path it can run. chained gives the fields a chained constructor of the same type sets (null where it sets
    // none); keeps, whether a base or chained constructor lets nothing see its object.
    ConstructorFieldFlowResult Follow(ManagedMethodBody method, IReadOnlyCollection<EntityKey> fields,
        Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained, Func<MethodInstanceModel, bool> keeps);
}

// A constructor that stores or takes the address of its argument 0 sets nothing, and its object counts as seen; any
// other is walked with an instance step made for this call.
internal sealed class InstanceConstructorFieldFlow(IConstructorFieldWalk walk, IInstanceConstructorStepFactory steps)
    : IInstanceConstructorFieldFlow
{
    private readonly IConstructorFieldWalk _walk = walk ?? throw new ArgumentNullException(nameof(walk));
    private readonly IInstanceConstructorStepFactory _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public ConstructorFieldFlowResult Follow(ManagedMethodBody method, IReadOnlyCollection<EntityKey> fields,
        Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained, Func<MethodInstanceModel, bool> keeps)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(chained);
        ArgumentNullException.ThrowIfNull(keeps);
        return ReplacesThis(method.ControlFlow.Graph.MethodBody)
            ? new([], Escaped: true)
            : _walk.Walk(method, fields, _steps.Create(chained, keeps));
    }

    private static bool ReplacesThis(CilMethodBody body) =>
        body.Instructions.Any(static instruction => instruction is
        {
            Operation: CilOperation.StoreArgument or CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: 0 },
        });
}
