// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structured.Targets;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.Targets.TargetFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured.Targets;

public sealed class StructuredHandlerEndValidatorTests
{
    private readonly StructuredHandlerEndValidator _validator = new();
    private readonly StructuredMethod _method = Method(EndFinally, Return, Condition(1, 1));

    private static StructuredSequence End => Sequence(Code(0));

    private static StructuredSequence Empty => StructuredSequence.Empty;

    [Fact]
    public void AnEndFinallyMayEndItsHandlerThroughTheRegionsFallingOutReachesTheEnd()
    {
        _validator.Validate(Sequence(Code(1), Code(0)), _method);
        _validator.Validate(Sequence(new StructuredIf(At(2), End, End)), _method);
        _validator.Validate(Sequence(new StructuredLoop(At(2), true, Empty, Empty, End)), _method);
        _validator.Validate(Sequence(new StructuredPostTestLoop(Empty, At(2), true, Empty, End)), _method);
        _validator.Validate(Sequence(new StructuredLabeledLoop(Id(1), End)), _method);
        _validator.Validate(Sequence(new StructuredLoopBreak()), _method);
    }

    [Fact]
    public void AnEndFinallyAnywhereElseIsRejected()
    {
        StructuredSequence[] handlers =
        [
            Sequence(Code(0), Code(1)),
            Sequence(new StructuredIf(At(2), End, Empty), Code(1)),
            Sequence(new StructuredIf(At(2), Empty, End), Code(1)),
            Sequence(new StructuredLoop(At(2), true, End, Empty, Empty)),
            Sequence(new StructuredLoop(At(2), true, Empty, End, Empty)),
            Sequence(new StructuredPostTestLoop(End, At(2), true, Empty, Empty)),
            Sequence(new StructuredPostTestLoop(Empty, At(2), true, End, Empty)),
            Sequence(new StructuredLabeledBlock(Id(1), End)),
        ];
        foreach (var handler in handlers)
        {
            Assert.Throws<InvalidOperationException>(() => _validator.Validate(handler, _method));
        }
    }
}
