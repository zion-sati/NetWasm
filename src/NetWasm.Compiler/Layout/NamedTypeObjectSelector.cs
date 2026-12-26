// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

// The types a reachable method names as a constant (typeof).
internal sealed class NamedTypeObjectSelector(
    ReachableProgram program,
    IObjectLayoutResolver objectLayouts,
    ITypeOperandResolver typeOperands) : ITypeObjectSelector
{
    private readonly ReachableProgram _program = program ?? throw new ArgumentNullException(nameof(program));
    private readonly IObjectLayoutResolver _objectLayouts = objectLayouts ?? throw new ArgumentNullException(nameof(objectLayouts));
    private readonly ITypeOperandResolver _typeOperands = typeOperands ?? throw new ArgumentNullException(nameof(typeOperands));

    public IReadOnlyCollection<TypeObjectSubject> Select() =>
        [.. _program.Methods.Values.Concat(_program.ConstructedMethods.Values)
            .SelectMany(Named)
            .DistinctBy(static type => type.CanonicalName)
            .Select(type => new TypeObjectSubject(type.CanonicalName, _objectLayouts.Resolve(type).TypeId.Value))];

    private IEnumerable<CliTypeIdentity> Named(ManagedMethodBody body) =>
        body.ControlFlow.Graph.Blocks
            .SelectMany(static block => block.Instructions)
            .Where(CilTypeMaterialization.UsesStaticTypeObject)
            .Select(instruction => _typeOperands.Resolve(instruction, body.Method));
}
