// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class InitialValueCodeReaderFactory(
    IMethodBodyReaderFactory bodies,
    IControlFlowGraphBuilderFactory graphs,
    ITypedStackValidatorFactory stacks,
    IMethodInstanceResolverFactory methodInstances,
    ICalledMethodResolverFactory calledMethods,
    ILiveObjectFinder liveObjects) : IInitialValueCodeReaderFactory
{
    private readonly IMethodBodyReaderFactory _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IControlFlowGraphBuilderFactory _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidatorFactory _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IMethodInstanceResolverFactory _methodInstances = methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly ICalledMethodResolverFactory _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ILiveObjectFinder _liveObjects = liveObjects ?? throw new ArgumentNullException(nameof(liveObjects));

    public IInitialValueCodeReader Create(MetadataCompilationSnapshot program, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        var pushes = new PushedValueCounter(_calledMethods.Create(metadata.Methods, _methodInstances.Create(program), metadata.Symbols));
        return new InitialValueCodeReader(_bodies.Create(program), new RectangularArrayCallRewriter(), _graphs.Create(),
            _stacks.Create(metadata.Types, metadata.Fields, metadata.Methods), pushes, new StackSlotOriginAnalyzer(pushes), _liveObjects);
    }
}
