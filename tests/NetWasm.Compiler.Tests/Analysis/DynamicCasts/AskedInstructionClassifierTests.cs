// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.DynamicCasts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.DynamicCasts;

// An instruction copied out of any helper, however deep, has been asked; one of the body, or of another method, has not.
public sealed class AskedInstructionClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("Casts");

    [Fact]
    public void AnInstructionOfAHelperHasBeenAsked()
    {
        var helper = new Helpers().Resolve("CastClass", []).CanonicalName;
        var other = Method("HelpersToo", "CastClass").CanonicalName;

        Assert.False(IsAsked(null));
        Assert.False(IsAsked(new InlineChain(other, null)));
        Assert.True(IsAsked(new InlineChain(helper, null)));
        Assert.True(IsAsked(new InlineChain(other, new InlineChain(helper, null))));
    }

    [Fact]
    public void RejectsMissingInput()
    {
        Assert.Throws<ArgumentNullException>(() => new AskedInstructionClassifier(null!));
        Assert.Throws<ArgumentNullException>(() => new AskedInstructionClassifier(new Helpers()).IsAsked(null!));
    }

    private static bool IsAsked(InlineChain? chain) => new AskedInstructionClassifier(new Helpers()).IsAsked(
        new CilInstruction(0, 1, CilOperation.CastClass, new CilOperand.None()) { InlinedFrom = chain });

    private static MethodInstanceModel Method(string type, string name)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        return new MethodInstanceModel(
            new MethodDefinitionModel(new EntityKey(Assembly, 0x06000001), new EntityKey(Assembly, 0x02000001), name, true, signature, 1),
            CliTypeIdentity.Named(Assembly, "Casts", type, false), [], signature);
    }

    private sealed class Helpers : IDynamicCastHelperResolver
    {
        public MethodInstanceModel Resolve(string name, ImmutableArray<CliTypeIdentity> methodArguments) => Method("Helpers", name);
    }
}
