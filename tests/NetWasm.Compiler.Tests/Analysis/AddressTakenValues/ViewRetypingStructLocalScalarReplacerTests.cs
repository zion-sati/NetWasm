// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// The struct replacer splits the body the view retyper returns, and its result is the decorator's.
public sealed class ViewRetypingStructLocalScalarReplacerTests
{
    private static readonly AssemblyIdentity Assembly = new("ViewRetypingStructLocalScalarReplacerUnitTests");

    [Fact]
    public void TheReplacerSplitsTheRetypedBody()
    {
        var (body, retyped, split) = (Body(1), Body(2), Body(3));
        var retyper = new Retyper(retyped);
        var replacer = new Replacer(split);

        var result = new ViewRetypingStructLocalScalarReplacer(retyper, replacer).Rewrite(body);

        Assert.Same(body, retyper.Bodies.Single());
        Assert.Same(retyped, replacer.Bodies.Single());
        Assert.Same(split, result);
    }

    [Fact]
    public void EveryCollaboratorIsRequired()
    {
        var (retyper, replacer) = (new Retyper(Body(1)), new Replacer(Body(2)));
        Assert.Throws<ArgumentNullException>(() => new ViewRetypingStructLocalScalarReplacer(null!, replacer));
        Assert.Throws<ArgumentNullException>(() => new ViewRetypingStructLocalScalarReplacer(retyper, null!));
        Assert.Throws<ArgumentNullException>(() => new ViewRetypingStructLocalScalarReplacer(retyper, replacer).Rewrite(null!));
        Assert.Empty(retyper.Bodies);
    }

    private static CilMethodBody Body(int token) =>
        new(new MethodDefinitionModel(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), $"M{token}", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1), 1, [], [new(0, 1, CilOperation.Return, new CilOperand.None())]);

    private sealed class Retyper(CilMethodBody result) : IStructViewLocalRetyper
    {
        public List<CilMethodBody> Bodies { get; } = [];

        public CilMethodBody Retype(CilMethodBody body)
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
