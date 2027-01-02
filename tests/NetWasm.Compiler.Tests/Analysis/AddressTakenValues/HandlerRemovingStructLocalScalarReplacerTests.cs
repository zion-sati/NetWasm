// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// The handlers are looked at once a struct in a method that has a finally or a fault handler was split, and never otherwise.
public sealed class HandlerRemovingStructLocalScalarReplacerTests
{
    private static readonly AssemblyIdentity Assembly = new("HandlerRemovingStructLocalScalarReplacerUnitTests");

    [Theory]
    [InlineData(CilExceptionRegionKind.Finally, true)]
    [InlineData(CilExceptionRegionKind.Fault, true)]
    [InlineData(CilExceptionRegionKind.Catch, false)]
    [InlineData(null, false)]
    public void ASplitLooksAtTheHandlersThatRunOnTheWayOut(CilExceptionRegionKind? kind, bool looks)
    {
        var (split, without) = (Body(2, kind), Body(3));
        var handlers = new Rule(without);

        var result = new HandlerRemovingStructLocalScalarReplacer(new Replacer(split), handlers).Rewrite(Body(1, kind));

        Assert.Same(looks ? without : split, result);
        Assert.Equal(looks ? [split] : [], handlers.Bodies);
    }

    [Fact]
    public void ABodyNothingWasSplitInStaysAsItIs()
    {
        var body = Body(1, CilExceptionRegionKind.Finally);
        var handlers = new Rule(Body(2));

        Assert.Same(body, new HandlerRemovingStructLocalScalarReplacer(new Replacer(body), handlers).Rewrite(body));
        Assert.Empty(handlers.Bodies);
    }

    [Fact]
    public void EveryCollaboratorIsRequired()
    {
        var (replacer, handlers) = (new Replacer(Body(1)), new Rule(Body(2)));
        Assert.Throws<ArgumentNullException>(() => new HandlerRemovingStructLocalScalarReplacer(null!, handlers));
        Assert.Throws<ArgumentNullException>(() => new HandlerRemovingStructLocalScalarReplacer(replacer, null!));
        Assert.Throws<ArgumentNullException>(() => new HandlerRemovingStructLocalScalarReplacer(replacer, handlers).Rewrite(null!));
    }

    private static CilMethodBody Body(int token, CilExceptionRegionKind? kind = null) =>
        new(new MethodDefinitionModel(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), $"M{token}", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1), 1, [],
            [new(0, 1, CilOperation.Nop, new CilOperand.None()), new(1, 1, CilOperation.EndFinally, new CilOperand.None()),
                new(2, 1, CilOperation.Return, new CilOperand.None())])
        {
            ExceptionRegions = kind is { } region ? [new(region, 0, 1, 1, 1, null, null)] : [],
        };

    private sealed class Replacer(CilMethodBody result) : IStructLocalScalarReplacer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => result;
    }

    private sealed class Rule(CilMethodBody result) : IMethodRewriteRule
    {
        public List<CilMethodBody> Bodies { get; } = [];

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Bodies.Add(body);
            return result;
        }
    }
}
