// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

public sealed class NestVersioningLoopVectorizerTests
{
    private static readonly CilMethodBody Original = Body(0);
    private static readonly CilMethodBody Versioned = Body(1);
    private static readonly CilMethodBody Vectorized = Body(2);
    private static readonly CilMethodBody Both = Body(3);

    [Fact]
    public void ANestIsVersionedAheadOfItsVectors()
    {
        var nests = new Rewriter((Original, Versioned));

        Assert.Same(Both, new NestVersioningLoopVectorizer(nests, new Rewriter((Original, Vectorized), (Versioned, Both))).Rewrite(Original));
        Assert.Equal(1, nests.Calls);
    }

    [Fact]
    public void WithoutANestTheVectorsStand()
    {
        var loops = new Rewriter((Original, Vectorized));

        Assert.Same(Vectorized, new NestVersioningLoopVectorizer(new Rewriter(), loops).Rewrite(Original));
        Assert.Equal(1, loops.Calls);
    }

    // The versioner's own turn comes later, once the other loop passes are done with the body.
    [Fact]
    public void WithoutVectorsNoNestIsVersioned()
    {
        var nests = new Rewriter((Original, Versioned));

        Assert.Same(Original, new NestVersioningLoopVectorizer(nests, new Rewriter()).Rewrite(Original));
        Assert.Equal(0, nests.Calls);
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        Assert.Throws<ArgumentNullException>(() => new NestVersioningLoopVectorizer(null!, new Rewriter()));
        Assert.Throws<ArgumentNullException>(() => new NestVersioningLoopVectorizer(new Rewriter(), null!));
        Assert.Throws<ArgumentNullException>(() => new NestVersioningLoopVectorizer(new Rewriter(), new Rewriter()).Rewrite(null!));
    }

    private static CilMethodBody Body(int maxStack)
    {
        var assembly = new AssemblyIdentity("fixture");
        return new(new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), "Run", true, MethodSignatureModel.Create(CliValueKind.Void), 1),
            maxStack, [], []);
    }

    // Gives each body its rewritten one, and any other body back.
    private sealed class Rewriter(params (CilMethodBody From, CilMethodBody To)[] rewrites) : IByRefLoopVersioner, IElementwiseLoopVectorizer
    {
        public int Calls { get; private set; }

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Calls++;
            return rewrites.Where(rewrite => ReferenceEquals(rewrite.From, body)).Select(static rewrite => rewrite.To).FirstOrDefault(body);
        }
    }
}
