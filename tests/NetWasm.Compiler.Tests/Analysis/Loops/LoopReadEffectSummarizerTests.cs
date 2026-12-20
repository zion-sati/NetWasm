// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using static ReadHoistingTestSupport;

// Over the loop `br 4; nop; nop; nop; ldarg.1; brtrue 1; ret` (entry jump 0, test 4, end 5) with scripted field effects and
// exits: what each instruction after the entry jump may change.
public sealed class LoopReadEffectSummarizerTests
{
    private static readonly RoslynLoop Loop = new(0, 4, 5);
    private static readonly EntityKey First = new(Fixture, 0x04000001);
    private static readonly EntityKey Second = new(Fixture, 0x04000002);

    [Fact]
    public void EachInstructionAfterTheEntryJumpAddsWhatItMayChange()
    {
        var effects = new ScriptedEffects
        {
            [1] = new FieldLoadEffect.FieldStore(First),
            [2] = new FieldLoadEffect.SlotStore((false, 0)),
            [3] = new FieldLoadEffect.StaticAccess("Fixture.Holder", Second, RunsInitializer: true),
            [4] = new FieldLoadEffect.StaticAccess("Fixture.Other", null, RunsInitializer: true),
            [5] = FieldLoadEffect.None.Instance,
        };

        var summary = Summarize(effects);

        Assert.Equal([1, 2, 3, 4, 5], effects.Asked);
        Assert.False(summary.ChangesEveryField);
        Assert.True(summary.StoredFields.SetEquals([First, Second]));
        Assert.True(summary.WrittenSlots.SetEquals([(false, 0)]));
        Assert.True(summary.StaticTypes.SetEquals(["Fixture.Holder", "Fixture.Other"]));
        Assert.Null(summary.Overwritten);
    }

    // A static access whose type's initializer never runs there (a type with no initializer, or one the static data
    // holds) runs nothing: its type joins no initializer set, and a store still changes its own static.
    [Fact]
    public void AStaticAccessThatRunsNoInitializerAddsNoStaticType()
    {
        var summary = Summarize(new ScriptedEffects
        {
            [3] = new FieldLoadEffect.StaticAccess("Fixture.Holder", Second, RunsInitializer: false),
            [4] = new FieldLoadEffect.StaticAccess("Fixture.Other", null, RunsInitializer: false),
        });

        Assert.Empty(summary.StaticTypes);
        Assert.True(summary.StoredFields.SetEquals([Second]));
        Assert.False(summary.ChangesEveryField);
    }

    [Fact]
    public void AnInstructionThatMayRunAnyCodeChangesEveryField() =>
        Assert.True(Summarize(new ScriptedEffects { [3] = FieldLoadEffect.Everything.Instance }).ChangesEveryField);

    // A store of a reference to an array element, a static access that runs an initializer, and whatever may run any
    // code may change the reference an element holds; a store of a number to an element, a field store or nothing do
    // not.
    [Theory]
    [InlineData("reference element", true)]
    [InlineData("initializer", true)]
    [InlineData("everything", true)]
    [InlineData("number element", false)]
    [InlineData("field", false)]
    [InlineData("none", false)]
    public void AStoreThatMayPutAReferenceInAnElementChangesReferenceElements(string effect, bool changes)
    {
        FieldLoadEffect store = effect switch
        {
            "reference element" => new FieldLoadEffect.ElementStore { MayStoreReference = true },
            "initializer" => new FieldLoadEffect.StaticAccess("Fixture.Holder", null, RunsInitializer: true),
            "everything" => FieldLoadEffect.Everything.Instance,
            "number element" => new FieldLoadEffect.ElementStore(),
            "field" => new FieldLoadEffect.FieldStore(First),
            _ => FieldLoadEffect.None.Instance,
        };

        Assert.Equal(changes, Summarize(new ScriptedEffects { [2] = store, [3] = FieldLoadEffect.None.Instance }).ChangesReferenceElements);
    }

    // A store of a reference to an element on a path that only leaves the loop changes nothing the loop reads again.
    [Fact]
    public void AReferenceElementStoreThatOnlyLeavesTheLoopChangesNoElement() =>
        Assert.False(Summarize(new ScriptedEffects { [2] = new FieldLoadEffect.ElementStore { MayStoreReference = true } },
            exits: [false, true, false, false, false]).ChangesReferenceElements);

    // Such as the constructor of the exception a guard throws: nothing it changes is read in the loop again.
    [Fact]
    public void AnInstructionEveryPathFromWhichLeavesTheLoopChangesNothing()
    {
        var effects = new ScriptedEffects { [2] = new FieldLoadEffect.FieldStore(First), [3] = FieldLoadEffect.Everything.Instance };

        var summary = Summarize(effects, exits: [false, true, true, false, false]);

        Assert.Equal([1, 4, 5], effects.Asked);
        Assert.Empty(summary.StoredFields);
        Assert.False(summary.ChangesEveryField);
    }

    // The first kind of field a store of a whole value may change through a pointer: an earlier kind replaces a later
    // one, a later kind does not.
    [Fact]
    public void TheFirstKindOfFieldAWholeValueStoreMayOverwriteIsKept()
    {
        var summary = Summarize(new ScriptedEffects
        {
            [1] = new FieldLoadEffect.FieldStore(First) { Overwrites = FieldContainer.Primitive },
            [2] = new FieldLoadEffect.FieldStore(First) { Overwrites = FieldContainer.Struct },
            [3] = new FieldLoadEffect.FieldStore(First) { Overwrites = FieldContainer.Primitive },
        });

        Assert.Equal(FieldContainer.Struct, summary.Overwritten);
    }

    // A slot whose address the method takes may change through it anywhere.
    [Fact]
    public void ASlotWhoseAddressIsTakenIsWritten()
    {
        var body = Body([To(CilOperation.Branch, 4), Local(CilOperation.LoadLocalAddress, 0), Op(CilOperation.Pop), Op(CilOperation.Nop),
            Arg(1), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return)]);

        var summary = new LoopReadEffectSummarizer(new Exits(new bool[5])).Summarize(Method(body, new ScriptedEffects()), Loop);

        Assert.True(summary.WrittenSlots.SetEquals([(false, 0)]));
    }

    [Fact]
    public void AMissingMethodFails() =>
        Assert.Throws<ArgumentNullException>(() => new LoopReadEffectSummarizer(new Exits(new bool[5])).Summarize(null!, Loop));

    private static LoopReadEffects Summarize(ScriptedEffects effects, bool[]? exits = null)
    {
        var body = Body([To(CilOperation.Branch, 4), Op(CilOperation.Nop), Op(CilOperation.Nop), Op(CilOperation.Nop), Arg(1),
            To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return)]);
        return new LoopReadEffectSummarizer(new Exits(exits ?? new bool[5])).Summarize(Method(body, effects), Loop);
    }

    // Each instruction's effect as scripted, None otherwise; the indexes asked for, in order.
    private sealed class ScriptedEffects : Dictionary<int, FieldLoadEffect>, IFieldLoadEffects
    {
        public List<int> Asked { get; } = [];

        public FieldLoadEffect Of(int index)
        {
            Asked.Add(index);
            return TryGetValue(index, out var effect) ? effect : FieldLoadEffect.None.Instance;
        }
    }

    private sealed class Exits(bool[] exits) : ILoopExitFinder
    {
        public bool[] Find(MethodBranchLayout layout, RoslynLoop loop) => exits;
    }
}
