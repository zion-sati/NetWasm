// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface ICreatedObjectStepFactory
{
    // The step of a method that creates objects, for one walk over the fields: keeps, whether a constructor lets nothing
    // see its object.
    IConstructorInstructionStep Create(IReadOnlyCollection<EntityKey> fields, Func<MethodInstanceModel, bool> keeps);
}

// A constructor called on the created object is read by itself for its own type's fields, whatever type the method is in,
// so a constructor of the method's own type sets what a base constructor's call does.
internal sealed class CreatedObjectStepFactory(
    IInstanceConstructorStepFactory constructorSteps,
    IBaseConstructedFieldReader constructed,
    IConstructorEscapeRecorder escapes) : ICreatedObjectStepFactory
{
    private readonly IInstanceConstructorStepFactory _constructorSteps = constructorSteps ?? throw new ArgumentNullException(nameof(constructorSteps));
    private readonly IBaseConstructedFieldReader _constructed = constructed ?? throw new ArgumentNullException(nameof(constructed));
    private readonly IConstructorEscapeRecorder _escapes = escapes ?? throw new ArgumentNullException(nameof(escapes));

    public IConstructorInstructionStep Create(IReadOnlyCollection<EntityKey> fields, Func<MethodInstanceModel, bool> keeps)
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(keeps);
        return new CreatedObjectStep(_constructorSteps.Create(callee => [.. _constructed.Read(callee, fields)], keeps), _constructed, _escapes);
    }
}
