// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structured.Targets;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.Targets.TargetFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured.Targets;

public sealed class StructuredTransferEndValidatorTests
{
    private readonly StructuredTransferEndValidator _validator = new();
    private readonly StructuredMethod _method = Method(Return, Jump(0), Condition(0, 1));

    private static StructuredSequence Back => Sequence(new StructuredLabelBranch(Id(0)));

    private static StructuredSequence Empty => StructuredSequence.Empty;

    [Fact]
    public void EveryPathOutOfTheEndTransfers()
    {
        StructuredRegion[] ends =
        [
            new StructuredLabelBranch(Id(0)),
            new StructuredLoopBreak(),
            new StructuredLoopContinue(),
            new StructuredDispatcherContinue(Id(0)),
            new StructuredLabeledLoop(Id(0), Back),
            new StructuredSwitch(At(2), [], [], Id(0)),
            Code(0),
            new StructuredIf(At(2), Back, Back),
            new StructuredLoop(At(2), true, Sequence(new StructuredIf(At(2), Empty, Empty)), Empty, Back),
            new StructuredLoop(At(2), true, Sequence(new StructuredLabeledBlock(Id(0), Empty)),
                Sequence(new StructuredLabeledLoop(Id(0), Empty), new StructuredLoop(null, true,
                    Sequence(new StructuredLoopBreak()), Empty, Empty)), Back),
        ];
        foreach (var end in ends)
        {
            _validator.Validate(Sequence(Code(1), end), _method);
        }
    }

    [Fact]
    public void AnEndThatCanBeReachedIsRejected()
    {
        var breaks = Sequence(new StructuredLoopBreak());
        StructuredRegion[] ends =
        [
            Code(1),
            new StructuredIf(At(2), Back, Empty),
            new StructuredIf(At(2), Empty, Back),
            new StructuredLoop(null, true, Empty, Empty, Back),
            new StructuredLoop(At(2), true, breaks, Empty, Back),
            new StructuredLoop(At(2), true, Empty, breaks, Back),
            new StructuredLoop(At(2), true, Sequence(new StructuredIf(At(2), breaks, Empty)), Empty, Back),
            new StructuredLoop(At(2), true, Sequence(new StructuredIf(At(2), Empty, breaks)), Empty, Back),
            new StructuredLoop(At(2), true, Sequence(new StructuredLabeledBlock(Id(0), breaks)), Empty, Back),
            new StructuredLoop(At(2), true, Sequence(new StructuredLabeledLoop(Id(0), breaks)), Empty, Back),
            new StructuredPostTestLoop(Back, At(2), true, Empty, Back),
        ];
        foreach (var end in ends)
        {
            Assert.Throws<InvalidOperationException>(() => _validator.Validate(Sequence(end), _method));
        }
        Assert.Throws<InvalidOperationException>(() => _validator.Validate(Empty, _method));
    }
}
