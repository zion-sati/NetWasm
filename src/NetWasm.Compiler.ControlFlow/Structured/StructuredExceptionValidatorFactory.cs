// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredExceptionValidatorFactory : IStructuredExceptionValidatorFactory
{
    public IStructuredExceptionValidator Create()
    {
        var roots = new StructuredRootGroupFinder();
        return new StructuredExceptionValidator(
            new StructuredExceptionIdentityValidator(),
            new StructuredExceptionGroupValidator(new StructuredExceptionClauseValidator()),
            new StructuredExceptionReachabilityValidator(
                roots,
                new StructuredExceptionReferenceFinder(roots),
                new StructuredExceptionParentMatcher()));
    }
}
