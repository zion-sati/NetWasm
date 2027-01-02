// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using Final = NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class ValidatedStructuredMethodBuilderTests
{
    [Fact]
    public void ConstructorRequiresEveryCapability()
    {
        IStructuredMethodLayoutBuilder layouts = new UnusedLayoutBuilder();
        IExceptionRegionOwnershipProjectorDraft exceptionRegionOwnership = new UnusedExceptionRegionOwnershipProjector();
        IStructuredControlFlowOwnershipResolverDraft ownership = new UnusedOwnershipResolver();
        IStructuredControlFlowValidatorDraft validator = new UnusedValidator();
        Final.IStructuredMethodCompleter completer = new UnusedCompleter();

        Assert.Throws<ArgumentNullException>(() =>
            new ValidatedStructuredMethodBuilder(null!, exceptionRegionOwnership, ownership, validator, completer));
        Assert.Throws<ArgumentNullException>(() =>
            new ValidatedStructuredMethodBuilder(layouts, null!, ownership, validator, completer));
        Assert.Throws<ArgumentNullException>(() =>
            new ValidatedStructuredMethodBuilder(layouts, exceptionRegionOwnership, null!, validator, completer));
        Assert.Throws<ArgumentNullException>(() =>
            new ValidatedStructuredMethodBuilder(layouts, exceptionRegionOwnership, ownership, null!, completer));
        Assert.Throws<ArgumentNullException>(() =>
            new ValidatedStructuredMethodBuilder(layouts, exceptionRegionOwnership, ownership, validator, null!));
    }

    private sealed class UnusedLayoutBuilder : IStructuredMethodLayoutBuilder
    {
        public StructuredMethodLayout Build(ValidatedControlFlowGraph validated) => throw new InvalidOperationException();
    }

    private sealed class UnusedExceptionRegionOwnershipProjector : IExceptionRegionOwnershipProjectorDraft
    {
        public StructuredMethodDraft Project(StructuredMethodDraft method) =>
            throw new InvalidOperationException();
    }

    private sealed class UnusedOwnershipResolver : IStructuredControlFlowOwnershipResolverDraft
    {
        public StructuredMethodDraft Resolve(StructuredMethodDraft method) => throw new InvalidOperationException();
    }

    private sealed class UnusedValidator : IStructuredControlFlowValidatorDraft
    {
        public void Validate(StructuredMethodDraft method) => throw new InvalidOperationException();
    }

    private sealed class UnusedCompleter : Final.IStructuredMethodCompleter
    {
        public Final.StructuredMethod Complete(StructuredMethodDraft draft) => throw new InvalidOperationException();
    }
}
