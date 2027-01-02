// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class ObjectPassageReaderTests
{
    private static readonly MethodInstanceModel Next = Method(1, "Next", isStatic: false, Pair);
    private static readonly ObjectCall Call = new(3, Next, 0);
    private readonly Parts _parts = new() { Consumer = 3, Use = new(ObjectArgumentUseKind.Passed, 0, Call), Summary = new(false, []) };
    private readonly ObjectPassageReader _reader;

    public ObjectPassageReaderTests() => _reader = new(_parts, _parts, _parts, _parts);

    private ObjectCall? Read() => _reader.Read(Facts(Body(new CilBuilder().Load(0).Return())), 0, Pair);

    [Fact]
    public void TheCallThatTakesTheObjectIsRead()
    {
        Assert.Equal(Call, Read());
        Assert.Equal((0, 3, Pair), _parts.Classified);
        Assert.Equal((Next, 0, Pair), _parts.Summarized);
    }

    [Fact]
    public void ALoadNothingKnownTakesIsNull()
    {
        _parts.Consumer = null;
        Assert.Null(Read());
    }

    [Fact]
    public void AnyUseButACallIsNull()
    {
        _parts.Use = new(ObjectArgumentUseKind.Field, 0);
        Assert.Null(Read());

        _parts.Use = null;
        Assert.Null(Read());
    }

    [Fact]
    public void ACalleeThatMayKeepTheObjectIsOpenedOrNull()
    {
        _parts.Summary = null;
        Assert.Null(Read());

        _parts.Openable = true;
        Assert.Equal(Call with { Opens = true }, Read());
    }

    [Fact]
    public void ACalleeMayReturnTheObject()
    {
        _parts.Summary = new(true, []);
        _parts.Openable = true;
        Assert.Equal(Call, Read());
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ObjectPassageReader(null!, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectPassageReader(_parts, null!, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectPassageReader(_parts, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectPassageReader(_parts, _parts, _parts, null!));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, 0, Pair));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(Facts(Body(new CilBuilder().Return())), 0, null!));
    }

    private sealed class Parts : IStackValueTakerFinder, IObjectConsumerClassifier, IParameterUseSummarizer, IOpenedCalleeClassifier
    {
        public bool Openable { get; set; }

        public int? Consumer { get; set; }

        public ObjectArgumentUse? Use { get; set; }

        public ParameterUseSummary? Summary { get; set; }

        public (int Load, int Consumer, CliTypeIdentity Type) Classified { get; private set; }

        public (MethodInstanceModel Callee, int Argument, CliTypeIdentity Type) Summarized { get; private set; }

        public bool Opens(ObjectCall call, CliTypeIdentity exactType) => Openable;

        public StackValueTaker? Find(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int producer, int above = 0) =>
            Consumer is { } consumer ? new(consumer, 0) : null;

        public ObjectArgumentUse? Classify(ObjectReplacementMethod method, int load, int consumer, CliTypeIdentity exactType)
        {
            Classified = (load, consumer, exactType);
            return Use;
        }

        public ParameterUseSummary? Summarize(MethodInstanceModel callee, int argument, CliTypeIdentity exactType)
        {
            Summarized = (callee, argument, exactType);
            return Summary;
        }
    }
}
