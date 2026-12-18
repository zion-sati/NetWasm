// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class CachingFinalizerResolverTests
{
    private static readonly AssemblyIdentity Assembly = new("in-memory");

    // Each type is resolved once, whether it has a finalizer or not, and later questions get the same answer.
    [Fact]
    public void ResolvesEachTypeOnce()
    {
        var withFinalizer = CliTypeIdentity.Named(Assembly, "Fixtures", "Owner", false);
        var without = CliTypeIdentity.Named(Assembly, "Fixtures", "Plain", false);
        var finalizer = new MethodInstanceModel(
            new MethodDefinitionModel(new EntityKey(Assembly, 20), new EntityKey(Assembly, 2), "Finalize", false,
                MethodSignatureModel.Create(CliValueKind.Void), 1)
            { IsVirtual = true },
            withFinalizer, [], MethodSignatureModel.Create(CliValueKind.Void));
        var inner = new Counting(type => type == withFinalizer ? finalizer : null);
        var resolver = new CachingFinalizerResolver(inner);

        for (var round = 0; round < 3; round++)
        {
            Assert.Same(finalizer, resolver.Resolve(withFinalizer));
            Assert.Null(resolver.Resolve(without));
        }

        Assert.Equal(1, inner.Asked[withFinalizer]);
        Assert.Equal(1, inner.Asked[without]);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new CachingFinalizerResolver(null!));
        Assert.Throws<ArgumentNullException>(() => new CachingFinalizerResolver(new Counting(_ => null)).Resolve(null!));
    }

    private sealed class Counting(Func<CliTypeIdentity, MethodInstanceModel?> answer) : IFinalizerResolver
    {
        public Dictionary<CliTypeIdentity, int> Asked { get; } = [];

        public MethodInstanceModel? Resolve(CliTypeIdentity allocatedType)
        {
            Asked[allocatedType] = Asked.GetValueOrDefault(allocatedType) + 1;
            return answer(allocatedType);
        }
    }
}
