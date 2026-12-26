// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

internal sealed class TypeFactBodyAnalyzer(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackSlotOriginAnalyzer origins,
    IStaticReferenceTypeAnalyzer staticTypes,
    ISoleStoreFinder stores,
    ICopyArgumentTypeReader argumentTypes) : ITypeFactBodyAnalyzer
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackSlotOriginAnalyzer _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IStaticReferenceTypeAnalyzer _staticTypes = staticTypes ?? throw new ArgumentNullException(nameof(staticTypes));
    private readonly ISoleStoreFinder _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly ICopyArgumentTypeReader _argumentTypes = argumentTypes ?? throw new ArgumentNullException(nameof(argumentTypes));

    public TypeFactBody Analyze(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var validated = _stacks.Validate(_graphs.Build(body));
        var producers = _origins.Analyze(validated);
        return new(body, validated, producers, _staticTypes.Analyze(validated), _stores.Find(validated, producers),
            _argumentTypes.Read(body));
    }
}
