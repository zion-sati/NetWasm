// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// The constrained call target resolver over the places to look, in the order they are tried: the type's own method
// implementations, the methods it declares, System.Enum's implementations for an enum, and the methods it inherits.
internal static class ConstrainedCallTargetResolverFactory
{
    public static ConstrainedCallTargetResolver Create(
        ITypeFinder types, IMethodRepository methods, IMethodImplementationResolver methodImplementations)
    {
        var signatures = new ConstrainedSignatureMatcher();
        var stackSignatures = new ConstrainedStackMatcher();
        var implementations = new MethodImplementationFinder(methodImplementations, signatures);
        return new([
            new ExplicitImplementationTargetFinder(implementations),
            new DeclaredMethodTargetFinder(methods, signatures, stackSignatures),
            new EnumImplementationTargetFinder(types, implementations),
            new InheritedMethodTargetFinder(types, methods, signatures, stackSignatures),
        ]);
    }
}
