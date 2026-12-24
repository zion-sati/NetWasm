// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReachableMethods;

internal sealed class ManagedBodyValidator(
    IControlFlowGraphBuilder graphBuilder,
    ITypedStackValidator stackValidator) : IManagedBodyValidator
{
    private readonly IControlFlowGraphBuilder _graphBuilder = graphBuilder ?? throw new ArgumentNullException(nameof(graphBuilder));
    private readonly ITypedStackValidator _stackValidator = stackValidator ?? throw new ArgumentNullException(nameof(stackValidator));

    public ManagedMethodBody Validate(MethodInstanceModel method, CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        var graph = _graphBuilder.Build(body);
        return new(method, _stackValidator.Validate(graph));
    }
}
