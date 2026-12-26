// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats.FormatFixtures;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats;

public sealed class ConstantCompositeFormatRewriterTests
{
    private readonly Steps _steps = new();
    private readonly CompositeFormatScan _scan = Scan([1], Text("{0}", 0), Op(CilOperation.Call, 1),
        Op(CilOperation.Return, 1));

    private ConstantCompositeFormatRewriter Rewriter()
    {
        _steps.Scan = _scan;
        return new(_steps, _steps, _steps, _steps, _steps, _steps, _steps, _steps, _steps, _steps, _steps);
    }

    [Fact]
    public void ABodyWithoutAFormatCallIsNotAnalyzed()
    {
        _steps.Call = null;

        Assert.Same(_scan.Body, Rewriter().Rewrite(_scan.Body));
        Assert.Equal(0, _steps.Analyses);
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void ACallAnyStepRefusesIsKept(bool located, bool received, bool read)
    {
        _steps.Sources = located ? _steps.Sources : null;
        _steps.Received = received;
        _steps.Format = read ? _steps.Format : null;

        Assert.Same(_scan.Body, Rewriter().Rewrite(_scan.Body));
        Assert.Equal(0, _steps.Writes);
    }

    [Theory]
    [InlineData(false, 16)]
    [InlineData(true, 18)]
    public void AFormatCallIsWrittenAndAParamsCallLeavesItsElementsOnTheStack(bool parameters, int maximumStack)
    {
        _steps.Call = new(2, false, Params: parameters);

        var rewritten = Rewriter().Rewrite(_scan.Body);

        Assert.Equal(1, _steps.Writes);
        Assert.NotSame(_scan.Body, rewritten);
        Assert.Equal(maximumStack, rewritten.MaxStack);
    }

    [Fact]
    public void ABodyIsRequired() => Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));

    [Theory]
    [InlineData(0, "formatCalls")]
    [InlineData(1, "graphs")]
    [InlineData(2, "stacks")]
    [InlineData(3, "origins")]
    [InlineData(4, "staticTypes")]
    [InlineData(5, "locator")]
    [InlineData(6, "receivers")]
    [InlineData(7, "formats")]
    [InlineData(8, "typer")]
    [InlineData(9, "texts")]
    [InlineData(10, "writer")]
    public void CollaboratorsAreRequired(int missing, string name)
    {
        var steps = Enumerable.Range(0, 11).Select(step => step == missing ? null : _steps).ToArray();

        Assert.Equal(name, Assert.Throws<ArgumentNullException>(() => new ConstantCompositeFormatRewriter(
            steps[0]!, steps[1]!, steps[2]!, steps[3]!, steps[4]!, steps[5]!, steps[6]!, steps[7]!, steps[8]!, steps[9]!,
            steps[10]!)).ParamName);
    }

    [Fact]
    public void TheFactoryComposesTheRewriter()
    {
        var unused = new Unused();
        _steps.Scan = _scan;
        _steps.Call = null;

        var rewriter = ConstantCompositeFormatRewriterFactory.Create(
            _steps, unused, unused, unused, unused, unused, unused, _steps, _steps, _steps, _steps);

        Assert.Same(_scan.Body, rewriter.Rewrite(_scan.Body));
    }

    private sealed class Unused : IToStringOnlyTypeClassifier, INullableTypeResolver, ITypeFinder, IMethodRepository,
        IMethodInstanceResolver, ISymbolFormatter
    {
        public bool IsToStringOnly(CliTypeIdentity type) => throw new NotSupportedException();

        public CliTypeIdentity? Resolve(CliTypeIdentity type) => throw new NotSupportedException();

        public TypeDefinitionModel FindType(string fullName, string feature) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();

        public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken,
            string methodDisplayName, int ilOffset, CliGenericContext? genericContext = null) =>
            throw new NotSupportedException();

        public string Format(EntityKey key) => throw new NotSupportedException();

        public string Format(MethodDefinitionModel method) => throw new NotSupportedException();
    }

    private sealed class Steps : ICompositeFormatCallResolver, IControlFlowGraphBuilder, ITypedStackValidator,
        IStackSlotOriginAnalyzer, IStaticReferenceTypeAnalyzer, ICompositeFormatArgumentLocator,
        ICompositeFormatReceiverVerifier, ICompositeFormatStringReader, ICompositeFormatArgumentTyper,
        ICompositeFormatTextSelector, ICompositeFormatCallWriter
    {
        public CompositeFormatScan Scan { get; set; } = null!;
        public CompositeFormatCall? Call { get; set; } = new CompositeFormatCall(1, false);
        public CompositeFormatSources? Sources { get; set; } = new(0, [new(1, 0, 1), new(1, 0, 1)], []);
        public bool Received { get; set; } = true;
        public ConstantFormat? Format { get; set; } = new(0, "encoded", 0, 0);
        public int Analyses { get; private set; }
        public int Writes { get; private set; }

        CompositeFormatCall? ICompositeFormatCallResolver.Resolve(CilInstruction instruction) =>
            instruction.Operation == CilOperation.Call ? Call : null;

        public ControlFlowGraph Build(CilMethodBody methodBody)
        {
            Analyses++;
            return Scan.Validated.Graph;
        }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) => Scan.Validated;

        StackSlotOrigins IStackSlotOriginAnalyzer.Analyze(ValidatedControlFlowGraph controlFlow) => Scan.Origins;

        ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>> IStaticReferenceTypeAnalyzer.Analyze(
            ValidatedControlFlowGraph controlFlow) => ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>.Empty;

        public CompositeFormatSources? Locate(CompositeFormatScan scan, int index, CompositeFormatCall call) => Sources;

        public bool Verify(CompositeFormatScan scan, int index, CompositeFormatCall call, int formatSlot) => Received;

        public ConstantFormat? Read(
            CompositeFormatScan scan, int index, CompositeFormatCall call, CompositeFormatSources sources) => Format;

        public CompositeFormatArguments Type(CompositeFormatScan scan, CompositeFormatSources sources, ConstantFormat format,
            Lazy<ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>> declared)
        {
            Assert.Empty(declared.Value);
            return new([], [], []);
        }

        public CliTypeIdentity[]? Select(
            CompositeFormatCall call, ConstantFormat format, CompositeFormatArguments arguments) => null;

        public void Write(ImmutableArray<CilInstruction>.Builder instructions, int index, CompositeFormatCall call,
            CompositeFormatSources sources, ConstantFormat format, CompositeFormatArguments arguments,
            CliTypeIdentity[]? texts) => Writes++;
    }
}
