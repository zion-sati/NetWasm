// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// The struct replacer splits the body the temporary forwarder returns, and its result is the decorator's.
public sealed class TemporaryForwardingStructLocalScalarReplacerTests
{
    private static readonly AssemblyIdentity Assembly = new("TemporaryForwardingStructLocalScalarReplacerUnitTests");

    [Fact]
    public void TheReplacerSplitsTheForwardedBody()
    {
        var (body, forwarded, split) = (Body(1), Body(2), Body(3));
        var forwarder = new Forwarder(forwarded);
        var replacer = new Replacer(split);

        var result = new TemporaryForwardingStructLocalScalarReplacer(forwarder, replacer).Rewrite(body);

        Assert.Same(body, forwarder.Bodies.Single());
        Assert.Same(forwarded, replacer.Bodies.Single());
        Assert.Same(split, result);
    }

    [Fact]
    public void EveryCollaboratorIsRequired()
    {
        var (forwarder, replacer) = (new Forwarder(Body(1)), new Replacer(Body(2)));
        Assert.Throws<ArgumentNullException>(() => new TemporaryForwardingStructLocalScalarReplacer(null!, replacer));
        Assert.Throws<ArgumentNullException>(() => new TemporaryForwardingStructLocalScalarReplacer(forwarder, null!));
        Assert.Throws<ArgumentNullException>(() => new TemporaryForwardingStructLocalScalarReplacer(forwarder, replacer).Rewrite(null!));
        Assert.Empty(forwarder.Bodies);
    }

    private static CilMethodBody Body(int token) =>
        new(new MethodDefinitionModel(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), $"M{token}", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1), 1, [], [new(0, 1, CilOperation.Return, new CilOperand.None())]);

    private sealed class Forwarder(CilMethodBody result) : IStructTemporaryForwarder
    {
        public List<CilMethodBody> Bodies { get; } = [];

        public CilMethodBody Forward(CilMethodBody body)
        {
            Bodies.Add(body);
            return result;
        }
    }

    private sealed class Replacer(CilMethodBody result) : IStructLocalScalarReplacer
    {
        public List<CilMethodBody> Bodies { get; } = [];

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Bodies.Add(body);
            return result;
        }
    }
}
