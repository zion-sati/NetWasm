// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Methods;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Methods;

public sealed class RuntimeAsyncMethodBuilderTests
{
    private static readonly RuntimeAsyncMethodBuilder Builder = new();

    [Fact]
    public void AMethodHasItsLoweredBodyAndItsResumerBesideIt()
    {
        using var assembly = CompiledAssembly.Of("""
            public class Work { public System.Threading.Tasks.Task<int> Result(int p0, int p1, int p2, int p3, int p4, int p5, int p6, int p7, int p8, int p9, int p10, int p11, int p12, int p13, int p14, int p15, int p16) => null!; public static void Nothing(int a) { } }
            """);
        var signature = assembly.Signature(assembly.Method("Result"));
        var key = assembly.Key(assembly.Method("Result"));
        var owner = new EntityKey(assembly.Identity, 0x02000002);
        var body = new EntityKey(assembly.Identity, RuntimeAsyncBodies.Token(key.MetadataToken));
        var method = new MethodDefinitionModel(key, owner, "Result", false, signature, 0x2050)
        {
            IsRuntimeAsync = true,
            RuntimeAsyncBody = body,
            GenericArity = 2,
            IsAggressiveInlining = true,
            IsNoInlining = true,
            IsSynchronized = true,
            IsStackTraceHidden = true,
        };

        var built = Builder.Build(method);

        Assert.True(RuntimeAsyncResumers.Needs(signature));
        Assert.Equal(2, built.Length);
        Assert.Equal((body, owner, "Result", false, key, 2), (built[0].Key, built[0].DeclaringType, built[0].Name, built[0].IsStatic,
            built[0].RuntimeAsyncBodyOf!.Value, built[0].GenericArity));
        Assert.True(built[0].IsAggressiveInlining && built[0].IsNoInlining && built[0].IsSynchronized && built[0].IsStackTraceHidden);
        Assert.Equal((RuntimeAsyncResumers.Token(key.MetadataToken), "<resume>Result", key, 2, true, 0), (built[1].Key.MetadataToken, built[1].Name,
            built[1].RuntimeAsyncResumer!.Value, built[1].GenericArity, built[1].IsStackTraceHidden, built[1].Signature.ParameterTypes.Length));
        Assert.Single(Builder.Build(method with { RuntimeAsyncBody = null }));
        Assert.Empty(Builder.Build(method with { IsRuntimeAsync = false }));
        Assert.Throws<ArgumentNullException>("method", () => Builder.Build(null!));
    }

    [Fact]
    public void AMethodWithoutAResultNeedsNoResumer()
    {
        using var assembly = CompiledAssembly.Of("public class Work { public static void Nothing(int a) { } }");
        var signature = assembly.Signature(assembly.Method("Nothing"));

        Assert.Single(Builder.Build(
            new(assembly.Key(assembly.Method("Nothing")), new(assembly.Identity, 0x02000002), "Nothing", true, signature, 0)
            {
                IsRuntimeAsync = true,
                RuntimeAsyncBody = new(assembly.Identity, RuntimeAsyncBodies.Token(assembly.Key(assembly.Method("Nothing")).MetadataToken)),
            }));
    }
}
