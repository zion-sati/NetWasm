// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// A method is one target by its name, whichever of its instances a call names it with.
public sealed class FlowTargetsTests
{
    private static readonly AssemblyIdentity Assembly = new("FlowTargets");
    private static readonly CliTypeIdentity Holder = CliTypeIdentity.Named(Assembly, "Fixture", "Holder", false);

    [Fact]
    public void InstancesOfOneNameAreOneTarget()
    {
        var targets = new FlowTargets(Graph());
        var method = Method(1);

        var target = targets.Get(method);

        Assert.Same(target, targets.Get(method));
        Assert.Same(target, targets.Get(Method(1)));
        Assert.NotSame(target, targets.Get(Method(2)));
        Assert.False(target.Reached);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new FlowTargets(null!));
        Assert.Throws<ArgumentNullException>(() => new FlowTargets(Graph()).Get(null!));
    }

    private static ReceiverFlowGraph Graph() => new(new Unasked(), UnboundedTypeRelationshipKeys.Instance, new TypePairMemo(), new RetypedReferences());

    private static MethodInstanceModel Method(int token)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.Primitive("void", CliValueKind.Void), []);
        return new(new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), $"M{token}", true, signature, 1), Holder, [], signature);
    }

    private sealed class Unasked : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) => throw new InvalidOperationException();
    }
}
