// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A type's first use runs its .cctor unless it has none or the one it has changes nothing. Every static call and
// static field access asks, in every closure round, so each type is looked up and classified once.
public sealed class TypeInitializerResolverTests
{
    private static readonly AssemblyIdentity Assembly = new("type-initializers");

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ATypeRunsOnlyAnInitializerWithEffects(bool hasInitializer, bool effectFree)
    {
        var type = Type(0x02000001, hasInitializer);
        var classifier = new CountingClassifier(effectFree);
        var resolver = new TypeInitializerResolver(new Methods(), classifier);

        var initializer = resolver.Resolve(type);

        Assert.Equal(hasInitializer && !effectFree, initializer is not null);
        Assert.Equal(hasInitializer ? 1 : 0, classifier.Count);
    }

    [Fact]
    public void EachTypeIsResolvedOnce()
    {
        var first = Type(0x02000001, true);
        var second = Type(0x02000002, true);
        var methods = new Methods();
        var classifier = new CountingClassifier(false);
        var resolver = new TypeInitializerResolver(methods, classifier);

        for (var use = 0; use < 3; use++)
        {
            Assert.Equal(".cctor", resolver.Resolve(first)?.Name);
            Assert.Equal(".cctor", resolver.Resolve(second)?.Name);
        }

        Assert.Equal(2, classifier.Count);
        // Each type's two methods are read once to find its initializer, and the initializer once to classify it.
        Assert.Equal(6, methods.Count);
    }

    // A type with a static method and, when asked for, a .cctor.
    private static TypeDefinitionModel Type(int token, bool hasInitializer) => new(new EntityKey(Assembly, token), "App",
        $"T{token:x}", false, [],
        hasInitializer ? [Method(token, 1), Method(token, 2)] : [Method(token, 1)]);

    private static EntityKey Method(int type, int index) => new(Assembly, 0x06000000 | (type & 0xff) << 4 | index);

    private sealed class Methods : IMethodRepository
    {
        public int Count { get; private set; }

        public MethodDefinitionModel GetMethod(EntityKey key)
        {
            Count++;
            var type = new EntityKey(Assembly, 0x02000000 | (key.MetadataToken >> 4 & 0xff));
            return new MethodDefinitionModel(key, type, (key.MetadataToken & 0xf) == 2 ? ".cctor" : "Run", true,
                MethodSignatureModel.Create(CliValueKind.Void), 1);
        }
    }

    private sealed class CountingClassifier(bool effectFree) : IEffectFreeTypeInitializerClassifier
    {
        public int Count { get; private set; }

        public bool Classify(MethodDefinitionModel initializer)
        {
            Count++;
            return effectFree;
        }
    }
}
