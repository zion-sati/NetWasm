// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeNames;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

namespace NetWasm.Compiler.Tests.Analysis.TypeNames;

using static Constants.ConstantRewriteTestSupport;
using static KnownTypeNameFixtures;

public sealed class KnownTypeNameRuleFactoryTests
{
    // typeof(Known).ToString() is text through the rules the factory makes, and the message rule is among them.
    [Fact]
    public void MakesTheRulesOfBothNameReadsAndMessages()
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedReference);
        var toString = new MethodInstanceModel(new(new(Assembly, 0x06000050), TypeKey, "ToString", false, signature, 1), Owner, [], signature);
        var helpers = new HexHoleHelpers();

        var rules = KnownTypeNameRuleFactory.Create(OperandCalledMethodResolver.Instance, new ObjectSymbols(), new KindNames(),
            new ControlFlowGraphBuilderFactory().Create(), Stacks(), helpers, helpers, helpers);

        Assert.Collection(rules, rule => Assert.IsType<KnownTypeNameCallRewriter>(rule), rule => Assert.IsType<KnownTypeNameFormatRewriter>(rule));
        var body = Body([Token(0), TypeOf(1, Known), Instruction(2, CilOperation.CallVirtual, new CilOperand.MethodInstance(toString)), .. Drops(3)]);
        Assert.Equal("DisplayName of Fixture.Known", Text(new MethodSpecializer(rules).Rewrite(body).Instructions[3]));
    }

    private sealed class ObjectSymbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => "System.Object";

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
