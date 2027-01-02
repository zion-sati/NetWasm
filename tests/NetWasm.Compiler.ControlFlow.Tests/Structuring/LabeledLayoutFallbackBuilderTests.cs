// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class LabeledLayoutFallbackBuilderTests
{
    private static readonly CilMethodBody ReturnBody = Body(CliValueKind.Void, 0, [], I(0, CilOperation.Return));

    private readonly ValidatedControlFlowGraph _validated = Validate(ReturnBody);
    private readonly StructuredMethod _inPlace = Structurize(ReturnBody);
    private readonly StructuredMethod _labeled = Structurize(ReturnBody);

    [Fact]
    public void AMethodLaidOutInPlaceNeedsNoLabels() =>
        Assert.Same(_inPlace, Build(() => _inPlace, () => throw new NotSupportedException()));

    [Fact]
    public void AMethodWithNoLayoutInPlaceIsLaidOutByLabels() =>
        Assert.Same(_labeled, Build(() => throw Rejected("in place"), () => _labeled));

    [Fact]
    public void AMethodWithNeitherIsReportedWithWhatTheLayoutInPlaceGotWrong() =>
        Assert.Equal("in place", Assert.Throws<StructuredMethodValidationException>(() =>
            Build(() => throw Rejected("in place"), () => throw Rejected("labels"))).InnerException!.Message);

    [Fact]
    public void AnyOtherFailureIsReportedAsItIs() =>
        Assert.Throws<NotSupportedException>(() => Build(() => throw new NotSupportedException(), () => _labeled));

    [Fact]
    public void ItsLayoutsAndAMethodAreRequired()
    {
        var layout = new Layout(_validated, () => _inPlace);

        Assert.Throws<ArgumentNullException>("inPlace", () => new LabeledLayoutFallbackBuilder(null!, layout));
        Assert.Throws<ArgumentNullException>("labeled", () => new LabeledLayoutFallbackBuilder(layout, null!));
        Assert.Throws<ArgumentNullException>("validated", () => new LabeledLayoutFallbackBuilder(layout, layout).Build(null!));
    }

    private StructuredMethod Build(Func<StructuredMethod> inPlace, Func<StructuredMethod> labeled) =>
        new LabeledLayoutFallbackBuilder(new Layout(_validated, inPlace), new Layout(_validated, labeled)).Build(_validated);

    private static StructuredMethodValidationException Rejected(string reason) => new(new InvalidOperationException(reason));

    private sealed class Layout(ValidatedControlFlowGraph expected, Func<StructuredMethod> build) : IValidatedStructuredMethodBuilder
    {
        public StructuredMethod Build(ValidatedControlFlowGraph validated)
        {
            Assert.Same(expected, validated);
            return build();
        }
    }
}
