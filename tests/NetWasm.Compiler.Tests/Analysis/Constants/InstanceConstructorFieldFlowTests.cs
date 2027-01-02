// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Code = (NetWasm.Compiler.Core.CilOperation Operation, NetWasm.Compiler.Core.CilOperand? Operand);

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// An instance constructor is walked with a step made for the call; one that replaces its argument 0 sets nothing and
// shows its object, unwalked.
public sealed class InstanceConstructorFieldFlowTests
{
    private static readonly MethodInstanceModel Constructor = Method(1, returns: Void, isStatic: false, name: ".ctor", parameters: [Object]);
    private static readonly EntityKey Field = new(Assembly, 0x04000010);

    [Fact]
    public void AConstructorIsWalkedWithAStepMadeForTheCall()
    {
        var walk = new RecordingWalk();
        var steps = new Steps();
        var flow = new InstanceConstructorFieldFlow(walk, steps);
        var body = Body(Constructor, [Arg(1), (CilOperation.StoreArgument, new CilOperand.Index(1)), Ret()]);
        Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained = _ => null;
        Func<MethodInstanceModel, bool> keeps = _ => true;
        Assert.Equal(RecordingWalk.Result, flow.Follow(body, [Field], chained, keeps));
        Assert.Equal([body], walk.Bodies);
        Assert.Equal([steps.Made], walk.Steps);
        Assert.Same(chained, steps.Chained);
        Assert.Same(keeps, steps.Keeps);
    }

    [Fact]
    public void AConstructorThatReplacesItsArgumentZeroSetsNothingAndShowsItsObject()
    {
        var walk = new RecordingWalk();
        var flow = new InstanceConstructorFieldFlow(walk, new Steps());
        foreach (var code in new Code[][]
        {
            [Null(), (CilOperation.StoreArgument, new CilOperand.Index(0)), Ret()],
            [(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)), Pop(), Ret()],
        })
        {
            var result = flow.Follow(Body(Constructor, code), [Field], _ => null, _ => true);
            Assert.Empty(result.Stored);
            Assert.True(result.Escaped);
        }
        Assert.Empty(walk.Steps);
    }

    [Fact]
    public void AMissingArgumentFails()
    {
        var flow = new InstanceConstructorFieldFlow(new RecordingWalk(), new Steps());
        var body = Body(Constructor, [Ret()]);
        Assert.Throws<ArgumentNullException>(() => flow.Follow(null!, [], _ => null, _ => true));
        Assert.Throws<ArgumentNullException>(() => flow.Follow(body, null!, _ => null, _ => true));
        Assert.Throws<ArgumentNullException>(() => flow.Follow(body, [], null!, _ => true));
        Assert.Throws<ArgumentNullException>(() => flow.Follow(body, [], _ => null, null!));
    }

    private sealed class Steps : IInstanceConstructorStepFactory
    {
        public IConstructorInstructionStep Made { get; } = new InstanceConstructorStep(new InstanceConstructorStepTests.BaseFields(),
            new ConstructorFieldAccessRecorder(), new ConstructorEscapeRecorder(new UnsetFieldFailer()), new ConstructorCallReader(), _ => null, _ => true);

        public Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?>? Chained { get; private set; }

        public Func<MethodInstanceModel, bool>? Keeps { get; private set; }

        public IConstructorInstructionStep Create(Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained, Func<MethodInstanceModel, bool> keeps)
        {
            Chained = chained;
            Keeps = keeps;
            return Made;
        }
    }

    private sealed class RecordingWalk : IConstructorFieldWalk
    {
        internal static readonly ConstructorFieldFlowResult Result = new([Field], Escaped: false);

        public List<IConstructorInstructionStep> Steps { get; } = [];

        public List<ManagedMethodBody> Bodies { get; } = [];

        public ConstructorFieldFlowResult Walk(ManagedMethodBody method, IReadOnlyCollection<EntityKey> fields, IConstructorInstructionStep step,
            bool hasObject)
        {
            Assert.True(hasObject);
            Bodies.Add(method);
            Steps.Add(step);
            return Result;
        }
    }
}
