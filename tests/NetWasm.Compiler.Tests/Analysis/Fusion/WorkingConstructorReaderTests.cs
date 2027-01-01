// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class WorkingConstructorReaderTests
{
    private static readonly CilInstruction Made = new(0, 1, CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1)));

    [Fact]
    public void AConstructorThatWorksAndKeepsItsObjectToItselfIsRead()
    {
        var parts = new Parts();

        Assert.Equal(Constructor(1), Create(parts).Read(Made));
    }

    [Theory]
    [InlineData("filled")]
    [InlineData("no such class")]
    [InlineData("no body")]
    [InlineData("initializer")]
    [InlineData("kept")]
    [InlineData("returned")]
    public void AnyOtherIsNone(string why) => Assert.Null(Create(new Parts { Why = why }).Read(Made));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var parts = new Parts();

        Assert.Throws<ArgumentNullException>("classes", () => new WorkingConstructorReader(null!, parts, parts, parts));
        Assert.Throws<ArgumentNullException>("filled", () => new WorkingConstructorReader(parts, null!, parts, parts));
        Assert.Throws<ArgumentNullException>("initializationTriggers", () => new WorkingConstructorReader(parts, parts, null!, parts));
        Assert.Throws<ArgumentNullException>("uses", () => new WorkingConstructorReader(parts, parts, parts, null!));
        Assert.Throws<ArgumentNullException>("instruction", () => Create(parts).Read(null!));
    }

    private static WorkingConstructorReader Create(Parts parts) => new(parts, parts, parts, parts);

    private sealed class Parts : IReplaceableClassReader, IReplaceableObjectTypeReader, IMethodInitializationTriggerClassifier, IParameterUseSummarizer
    {
        public string Why { get; init; } = "";

        MethodInstanceModel? IReplaceableClassReader.Read(CilInstruction instruction) => Why switch
        {
            "no such class" => null,
            "no body" => Constructor(1) with { Definition = Constructor(1).Definition with { RelativeVirtualAddress = 0 } },
            _ => Constructor(1),
        };

        CliTypeIdentity? IReplaceableObjectTypeReader.Read(CilInstruction instruction) => Why == "filled" ? Pair : null;

        public bool Classify(MethodDefinitionModel method) => Why == "initializer";

        public ParameterUseSummary? Summarize(MethodInstanceModel callee, int argument, CliTypeIdentity exactType)
        {
            Assert.Equal((Constructor(1), 0, Pair), (callee, argument, exactType));
            return Why == "kept" ? null : new(Returns: Why == "returned", []);
        }
    }
}
