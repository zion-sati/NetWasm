// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class DispatchedLayoutFallbackBuilderTests
{
    private static readonly CilMethodBody ReturnBody = Body(CliValueKind.Void, 0, [], I(0, CilOperation.Return));

    [Fact]
    public void AMethodLaidOutInPlaceNeedsNoOtherLayout()
    {
        var validated = Validate(ReturnBody);
        var method = Structurize(ReturnBody);
        var inPlace = new Fixed(validated, method);
        var dispatched = new Fixed(validated, method);

        Assert.Same(method, Builder(inPlace, dispatched).Build(validated));

        Assert.Equal(1, inPlace.Calls);
        Assert.Equal(0, dispatched.Calls);
    }

    [Fact]
    public void AMethodWhoseLayoutIsRejectedIsLaidOutThroughDispatchers()
    {
        var validated = Validate(ReturnBody);
        var method = Structurize(ReturnBody);
        var dispatched = new Fixed(validated, method);

        var result = Builder(new Rejected("in place"), dispatched).Build(validated);

        Assert.Equal(1, dispatched.Calls);
        Assert.Null(method.RejectedLayout);
        Assert.Equal(method with { RejectedLayout = "in place" }, result);
    }

    [Fact]
    public void AMethodBothLayoutsFailIsReportedWithBothReasons()
    {
        var error = Assert.Throws<AggregateException>(() =>
            Builder(new Rejected("in place"), new Rejected("dispatched")).Build(Validate(ReturnBody)));

        Assert.All(error.InnerExceptions, inner => Assert.IsType<StructuredMethodValidationException>(inner));
        Assert.Equal(["in place", "dispatched"], error.InnerExceptions.Select(inner => inner.InnerException!.Message));
    }

    [Fact]
    public void AnyOtherFailureIsReportedAsItIs()
    {
        var validated = Validate(ReturnBody);
        var dispatched = new Fixed(validated, Structurize(ReturnBody));

        Assert.Throws<NotSupportedException>(() => Builder(new Broken(), dispatched).Build(validated));

        Assert.Equal(0, dispatched.Calls);
    }

    [Fact]
    public void ItRequiresItsLayoutsAndAMethod()
    {
        var unused = new Broken();

        Assert.Throws<ArgumentNullException>(() => new DispatchedLayoutFallbackBuilder(null!, unused));
        Assert.Throws<ArgumentNullException>(() => new DispatchedLayoutFallbackBuilder(unused, null!));
        Assert.Throws<ArgumentNullException>(() => Builder(unused, unused).Build(null!));
    }

    private static DispatchedLayoutFallbackBuilder Builder(
        IValidatedStructuredMethodBuilder inPlace, IValidatedStructuredMethodBuilder dispatched) =>
        new(inPlace, dispatched);

    private sealed class Fixed(ValidatedControlFlowGraph expected, StructuredMethod method) : IValidatedStructuredMethodBuilder
    {
        public int Calls { get; private set; }

        public StructuredMethod Build(ValidatedControlFlowGraph validated)
        {
            Assert.Same(expected, validated);
            Calls++;
            return method;
        }
    }

    private sealed class Rejected(string reason) : IValidatedStructuredMethodBuilder
    {
        public StructuredMethod Build(ValidatedControlFlowGraph validated) =>
            throw new StructuredMethodValidationException(new InvalidOperationException(reason));
    }

    private sealed class Broken : IValidatedStructuredMethodBuilder
    {
        public StructuredMethod Build(ValidatedControlFlowGraph validated) => throw new NotSupportedException();
    }
}
