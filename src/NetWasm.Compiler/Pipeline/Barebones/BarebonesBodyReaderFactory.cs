// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Pipeline.Barebones.Exceptions;
using NetWasm.Compiler.Pipeline.Barebones.Records;

namespace NetWasm.Compiler.Pipeline.Barebones;

// Bodies as a program without a runtime runs them.
internal sealed class BarebonesBodyReaderFactory(
    IMethodBodyReaderFactory bodies, ITypeFinderFactory types, IMethodRepositoryFactory methods, IMethodInstanceResolverFactory methodInstances) : IMethodBodyReaderFactory
{
    private readonly IMethodBodyReaderFactory _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly ITypeFinderFactory _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepositoryFactory _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolverFactory _methodInstances = methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));

    // Bodies that are read again come from the inner reader's memory and are rewritten again: remembering is done here as well.
    public IMethodBodyReader Create(MetadataCompilationSnapshot snapshot, RuntimeAsyncLowering? lowering = null)
    {
        var (types, methods) = (_types.Create(snapshot), _methods.Create(snapshot));
        var calls = new LibraryCallReader(methods);
        return new RememberingMethodBodyReader(new CountedThrowBodyReader(
            new RewrittenBodyReader(_bodies.Create(snapshot, lowering),
            [
                new RecordTypeRewriter(types, methods, _methodInstances.Create(snapshot)),
                new ConstrainedGetTypeRewriter(calls),
                new ExactTypeTestRewriter(types, methods, calls, new BranchLandingReader()),
                new LibraryThrowStopper(new BranchTargetFinder()),
            ]),
            new CountedThrowInserter(new CilBodyLayout(), new ThrownExceptionMethodFinder(types, methods), new CaughtThrowEnder(), new CatchMerger())));
    }
}
