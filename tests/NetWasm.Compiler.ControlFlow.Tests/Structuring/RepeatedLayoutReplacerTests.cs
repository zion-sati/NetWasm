// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class RepeatedLayoutReplacerTests
{
    private readonly ValidatedControlFlowGraph _validated = Validate(Body(CliValueKind.Void, 0, [], I(0, CilOperation.Return)));
    private readonly StructuredMethodLayout _inPlace = new(StructuredSequenceDraft.Empty, []);
    private readonly StructuredMethodLayout _labeled = new(StructuredSequenceDraft.Empty, []);

    [Fact]
    public void ALayoutThatRepeatsNoProtectedBlockIsKept() =>
        Assert.Same(_inPlace, Build(() => throw new NotSupportedException(), repeated: false));

    [Fact]
    public void ALayoutThatRepeatsItsProtectedBlocksIsReplaced() => Assert.Same(_labeled, Build(() => _labeled, repeated: true));

    [Fact]
    public void ItIsKeptWhereLabelsHaveNoForm() =>
        Assert.Same(_inPlace, Build(() => throw new StructuredMethodValidationException(new("labels")), repeated: true));

    [Fact]
    public void ItsPartsAndAMethodAreRequired()
    {
        var layout = new Layout(_validated, () => _inPlace);
        var classifier = new Repeats(_inPlace, false);

        Assert.Throws<ArgumentNullException>("inPlace", () => new RepeatedLayoutReplacer(null!, layout, classifier));
        Assert.Throws<ArgumentNullException>("labeled", () => new RepeatedLayoutReplacer(layout, null!, classifier));
        Assert.Throws<ArgumentNullException>("repeated", () => new RepeatedLayoutReplacer(layout, layout, null!));
        Assert.Throws<ArgumentNullException>("validated", () => new RepeatedLayoutReplacer(layout, layout, classifier).Build(null!));
    }

    private StructuredMethodLayout Build(Func<StructuredMethodLayout> labeled, bool repeated) =>
        new RepeatedLayoutReplacer(new Layout(_validated, () => _inPlace), new Layout(_validated, labeled), new Repeats(_inPlace, repeated))
            .Build(_validated);

    private sealed class Layout(ValidatedControlFlowGraph expected, Func<StructuredMethodLayout> build) : IStructuredMethodLayoutBuilder
    {
        public StructuredMethodLayout Build(ValidatedControlFlowGraph validated)
        {
            Assert.Same(expected, validated);
            return build();
        }
    }

    private sealed class Repeats(StructuredMethodLayout expected, bool repeated) : IRepeatedProtectedBlockClassifier
    {
        public bool Classify(StructuredMethodLayout layout)
        {
            Assert.Same(expected, layout);
            return repeated;
        }
    }
}
