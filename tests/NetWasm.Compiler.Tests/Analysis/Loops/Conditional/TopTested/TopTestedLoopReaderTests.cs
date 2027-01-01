// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.TopTested.ListBodies;
using NumberList = NetWasm.Compiler.Tests.Analysis.Loops.Conditional.DesktopCilRunner.NumberList;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional.TopTested;

// Lists of every size around a vector's, with the match at every position, read by a loop and its rewritten form on desktop:
// the same result or exception, and vectors loaded exactly where the list is whole, unchanged since the loop began and long
// enough.
public sealed class TopTestedLoopReaderTests
{
    private delegate int Run(NumberList? list, int start, int version, int limit);

    [Theory]
    [InlineData("search")]
    [InlineData("sum")]
    [InlineData("the element after the index")]
    [InlineData("other tests")]
    [InlineData("value tests")]
    [InlineData("value tests, exits not taken")]
    [InlineData("value tests of equality")]
    [InlineData("value tests of equality, exits not taken")]
    [InlineData("a sum that goes back by way of nothing")]
    [InlineData("a sum that goes back on the version")]
    [InlineData("a search that goes back on the version")]
    [InlineData("value tests, a sum that goes back on the index")]
    [InlineData("value tests, a search that goes back on the index")]
    [InlineData("a search the code before it runs into")]
    [InlineData("a sum the code before it runs into")]
    public void ListsReadAsTheyDid(string name)
    {
        var (original, rewritten) = Compile(Source(name));
        for (var size = 0; size <= 11; size++)
        {
            for (var at = -1; at < size; at++)
            {
                foreach (var start in (int[])[0, 1])
                {
                    var items = new int[size + 3];
                    // Past the size too: the array is longer than the list.
                    Array.Fill(items, 100, size, 3);
                    if (at >= 0) items[at] = 50 + at;
                    if (at >= 0 && at + 2 < size) items[at + 2] = 90;
                    var list = new NumberList { Items = items, Size = size };
                    var expected = original(list, start, 0, 10);
                    DesktopCilRunner.Loads = 0;

                    Assert.Equal(expected, rewritten(list, start, 0, 10));
                    Assert.Equal(size - start >= 4, DesktopCilRunner.Loads > 0);
                }
            }
        }

        // No list, no array, one shorter than the list says, a list changed since, and an index before the first.
        Scalar(null, 0, 0);
        // The value tests leave before they read the list.
        Scalar(null, 0, 1);
        Scalar(new NumberList { Size = 8 }, 0, 0);
        Scalar(new NumberList { Items = new int[7], Size = 8 }, 0, 0);
        Scalar(new NumberList { Items = new int[8], Size = 8, Version = 1 }, 0, name.StartsWith("value", StringComparison.Ordinal) ? 1 : 0);
        Scalar(new NumberList { Items = new int[9], Size = 8 }, -1, 0);

        void Scalar(NumberList? list, int start, int version)
        {
            DesktopCilRunner.Loads = 0;
            Assert.Equal(Outcome(original, list, start, version), Outcome(rewritten, list, start, version));
            Assert.Equal(0, DesktopCilRunner.Loads);
        }
    }

    // IL names a field of a list that is not generic by its definition alone: the loop reads it once as well.
    [Theory]
    [InlineData("search")]
    [InlineData("sum")]
    [InlineData("value tests")]
    public void FieldsNamedByTheirDefinitionsAreReadAsTheirInstancesAre(string name)
    {
        var loop = Assemble(Source(name));
        var named = FieldNames.ByDefinition(loop);

        var rewritten = Vectorizer(new DesktopCilRunner()).Rewrite(named);

        Assert.NotSame(named, rewritten);
        Assert.Equal(FieldNames.ByDefinition(Vectorizer(new DesktopCilRunner()).Rewrite(loop)).Instructions, rewritten.Instructions);
    }

    // foreach over an array in an iterator, which reads its length at every element.
    [Theory]
    [InlineData(SearchBody)]
    [InlineData(SumBody)]
    public void ArraysReadAsTheyDid(string body)
    {
        var (original, rewritten) = Compile(OverAnArray(body));
        for (var size = 0; size <= 11; size++)
        {
            for (var at = 0; at < size; at++)
            {
                var items = new int[size];
                items[at] = 50 + at;
                items[size - 1] = 90;
                Same(new() { Items = items }, 0, size >= 4);
                Same(new() { Items = items }, 1, size >= 5);
            }
        }

        // No array, and an index before the first.
        Same(new(), 0, vectors: false);
        Same(new() { Items = new int[9] }, -1, vectors: false);

        void Same(NumberList list, int start, bool vectors)
        {
            var expected = Outcome(original, list, start, 0);
            DesktopCilRunner.Loads = 0;
            Assert.Equal(expected, Outcome(rewritten, list, start, 0));
            Assert.Equal(vectors, DesktopCilRunner.Loads > 0);
        }
    }

    private static string Source(string name) => name switch
    {
        "search" => Entry + SearchBody + Copy + VersionTest + SizeTest + Element + Next + Exits,
        "the element after the index" => Entry + SearchBody + Copy + VersionTest + SizeTest + "ldloc 2; ldfld Items; ldloc 0; ldc 1; add; ldelem; stloc 3; " + Next + Exits,
        "sum" => Entry + SumBody + Copy + VersionTest + SizeTest + Element + Next + Exits,
        // Every test the other way round, and the step after the condition.
        "other tests" => Entry + ":start; ldarg 2; ldloc 1; ldfld Version; bne.un changed; ldloc 0; ldloc 1; ldfld Size; blt.un inside; ldc -1; ret; " +
            ":inside; ldloc 1; ldfld Items; ldloc 0; ldelem; ldarg 3; bgt found; ldloc 0; ldc 1; add; stloc 0; br start; :changed; ldc -7; ret; :found; ldloc 0; ret",
        "value tests" => Entry + ":start; ldarg 2; brtrue other; ldloc 0; ldloc 1; ldfld Size; bge end; ldloc 1; ldfld Items; ldloc 0; ldelem; ldarg 3; bgt found; " +
            "ldloc 0; ldc 1; add; stloc 0; br start; :other; ldc -7; ret; :end; ldc -1; ret; :found; ldloc 0; ret",
        "value tests of equality" => Entry + ":start; ldarg 2; ldc 1; beq other; ldarg 3; brfalse other; " + CountedSearch + "; :other; ldc -7; ret",
        "value tests of equality, exits not taken" => Entry + ":start; ldarg 2; ldc 1; bne.un go; ldc -7; ret; :go; ldarg 3; brtrue on; ldc -7; ret; :on; " + CountedSearch,
        "a sum that goes back on the version" => Entry + ":body; " + SizeTest + Element + "ldloc 0; ldc 1; add; stloc 0; " + SumTested + Copy + BackOnTheVersion,
        "a search that goes back on the version" => Entry + ":body; " + SizeTest + Element + "ldloc 0; ldc 1; add; stloc 0; " + SearchTested + Copy + BackOnTheVersion,
        "value tests, a sum that goes back on the index" => Entry + ":body; " + ElementOfTheList + "ldloc 0; ldc 1; add; stloc 0; " + SumTested + BackOnTheIndex,
        "value tests, a search that goes back on the index" => Entry + ":body; " + ElementOfTheList + "ldloc 0; ldc 1; add; stloc 0; " + SearchTested + BackOnTheIndex,
        "a search the code before it runs into" => RunInto + "ldloc 3; ldarg 3; ble start; :end; ldloc 3; ret",
        "a sum the code before it runs into" => RunInto + "ldloc 3; ldarg 3; ble start; ldloc 4; ldloc 3; add; stloc 4; br start; :end; ldloc 4; ret",
        "a sum that goes back by way of nothing" => Entry + ":body; ldloc 3; ldarg 3; ble less; ldloc 4; ldloc 3; add; stloc 4; br start; :less; nop; br start; " +
            Copy + VersionTest + SizeTest + Element + Next + Exits,
        _ => Entry + ":start; ldarg 2; brfalse zero; ldc -7; ret; :zero; ldloc 0; ldloc 1; ldfld Size; blt inside; ldc -1; ret; :inside; ldloc 1; ldfld Items; ldloc 0; " +
            "ldelem; ldarg 3; bgt found; ldloc 0; ldc 1; add; stloc 0; br start; :found; ldloc 0; ret",
    };

    // Loops no branch enters.
    private const string RunInto = "ldarg 0; stloc 1; ldarg 1; stloc 0; " + Copy + VersionTest + SizeTest + Element + "ldloc 0; ldc 1; add; stloc 0; ";

    // The same loops with their start at the bottom, whose last test goes back.
    private const string SumTested = "ldloc 3; ldarg 3; ble start; ldloc 4; ldloc 3; add; stloc 4; ";
    private const string SearchTested = "ldloc 3; ldarg 3; bgt found; ";
    private const string ElementOfTheList = "ldloc 1; ldfld Items; ldloc 0; ldelem; stloc 3; ";
    private const string BackOnTheVersion = "ldarg 2; ldloc 1; ldfld Version; beq body; ldc -7; ret; " + Exits;
    private const string BackOnTheIndex = ":start; ldarg 2; brtrue other; ldloc 0; ldloc 1; ldfld Size; blt.un body; " + Exits + "; :other; ldc -7; ret";

    private const string CountedSearch = "ldloc 0; ldloc 1; ldfld Size; bge end; ldloc 1; ldfld Items; ldloc 0; ldelem; ldarg 3; bgt found; " +
        "ldloc 0; ldc 1; add; stloc 0; br start; :end; ldc -1; ret; :found; ldloc 0; ret";

    // Changes to the loop that leave it no list to read once, or not one element an iteration.
    [Theory]
    [InlineData("the size is another number each time", Entry + SearchBody + Copy + "ldloc 0; ldloc 3; bge.un end; " + Element + Next + Exits)]
    [InlineData("the size is a product", Entry + SearchBody + Copy + "ldloc 0; ldloc 2; ldfld Size; ldc 2; mul; bge.un end; " + Element + Next + Exits)]
    [InlineData("the size is compared with the index and a number", Entry + SearchBody + Copy + "ldloc 0; ldarg 2; add; ldloc 2; ldfld Size; bge.un end; " + Element + Next + Exits)]
    [InlineData("the size is compared with the index, converted", Entry + SearchBody + Copy + "ldloc 0; conv.i4; ldloc 2; ldfld Size; bge.un end; " + Element + Next + Exits)]
    [InlineData("it leaves past the size", Entry + SearchBody + Copy + "ldloc 0; ldloc 2; ldfld Size; bgt end; " + Element + Next + Exits)]
    [InlineData("it leaves before the size", Entry + SearchBody + Copy + "ldloc 0; ldloc 2; ldfld Size; blt end; " + Element + Next + Exits)]
    [InlineData("the version is compared for order", Entry + SearchBody + Copy + "ldarg 2; ldloc 1; ldfld Version; bgt end; " + SizeTest + Element + Next + Exits)]
    [InlineData("a test of what the loop writes", Entry + SearchBody + Copy + "ldloc 3; ldc 5; beq end; " + SizeTest + Element + Next + Exits)]
    [InlineData("a test of a product", Entry + SearchBody + Copy + "ldarg 2; ldarg 2; mul; ldc 1; beq end; " + SizeTest + Element + Next + Exits)]
    [InlineData("no test before the condition", Entry + ":start; " + "ldloc 1; ldfld Items; ldloc 0; ldelem; ldarg 3; bgt end; " + "ldloc 0; ldc 1; add; stloc 0; br start; " + Exits)]
    [InlineData("a copy written again", Entry + ":body; ldloc 3; ldloc 4; add; ldarg 3; ble start; br found; " + Copy + "ldloc 5; stloc 4; " + SizeTest + Element + "ldloc 3; stloc 4; " + Next + Exits)]
    [InlineData("a loop with no test", Entry + ":start; ldloc 1; ldfld Items; ldloc 0; ldelem; stloc 3; br start; " + Exits)]
    [InlineData("a search the code goes on from", RunInto + "ldloc 3; ldarg 3; ble start; br found; :end; ldloc 4; ret; :found; ldloc 0; ret")]
    [InlineData("a condition before the size", Entry + ":start; ldloc 1; ldfld Items; ldloc 0; ldelem; ldarg 3; ble start; " + SizeTest + "br start; " + Exits)]
    [InlineData("two steps", Entry + SearchBody + Copy + SizeTest + Element + "ldloc 0; ldc 1; add; stloc 0; " + Next + Exits)]
    [InlineData("no step", Entry + SearchBody + Copy + SizeTest + Element + "br body; " + Exits)]
    [InlineData("a step only a match runs", Entry + ":body; ldloc 3; ldarg 3; ble start; ldloc 0; ldc 1; add; stloc 0; ldloc 4; ldloc 3; add; stloc 4; br start; " + Copy + SizeTest + Element + "br body; " + Exits)]
    [InlineData("a step only a match runs, in a loop that goes back on the index", Entry + ":body; " + ElementOfTheList + "ldloc 3; ldarg 3; ble start; ldloc 0; ldc 1; add; stloc 0; ldloc 4; ldloc 3; add; stloc 4; " + BackOnTheIndex)]
    [InlineData("a step of 2", Entry + SearchBody + Copy + SizeTest + Element + "ldloc 0; ldc 2; add; stloc 0; br body; " + Exits)]
    [InlineData("the index read after the step", Entry + ":body; ldloc 3; ldloc 0; ble start; br found; " + Copy + SizeTest + Element + Next + Exits)]
    [InlineData("more after the exit", Entry + ":body; ldloc 3; ldarg 3; ble on; br found; :on; ldloc 3; stloc 4; br start; " + Copy + SizeTest + Element + Next + Exits)]
    [InlineData("a field of what the loop writes", Entry + ":start; " + "ldloc 0; ldloc 1; ldfld Size; bge.un end; ldloc 1; stloc 2; ldloc 2; ldfld Items; ldloc 0; ldelem; ldarg 3; bgt found; ldloc 0; ldc 1; add; stloc 0; br start; " + Exits)]
    [InlineData("both ways of a condition do something", Entry + ":body; ldloc 3; ldarg 3; ble less; ldc 1; stloc 4; br start; :less; ldc 2; stloc 4; br start; " + Copy + SizeTest + Element + Next + Exits)]
    [InlineData("entered in two places", Entry + SearchBody + Copy + SizeTest + Element + Next + Exits + "; br body")]
    [InlineData("entered past the start", "ldarg 0; stloc 1; ldarg 1; stloc 0; br end; " + SearchBody + Copy + SizeTest + Element + Next + Exits)]
    [InlineData("jumps to an earlier place", Entry + SearchBody + Copy + SizeTest + Element + "ldloc 0; ldc 1; add; stloc 0; br elsewhere; " + Exits + "; :elsewhere; ret")]
    [InlineData("the array of a list the loop is given", Entry + SearchBody + Copy + SizeTest + "ldarg 0; ldfld Items; ldloc 0; ldelem; stloc 3; " + Next + Exits)]
    [InlineData("a start that never comes back", Entry + ":body; ldc 1; stloc 4; :start; ldloc 4; ret; br body")]
    [InlineData("a loop inside that a match goes round", Entry + ":body; ldloc 3; ldarg 3; ble start; ldloc 4; ldc 1; add; stloc 4; br body; " + Copy + SizeTest + Element + Next + Exits)]
    [InlineData("a loop inside", Entry + ":body; ldloc 4; ldc 1; add; stloc 4; ldloc 4; ldarg 3; ble body; br start; " + Copy + SizeTest + Element + Next + Exits)]
    public void OtherLoopsStayAsTheyWere(string reason, string source)
    {
        var loop = Assemble(source);

        Assert.True(ReferenceEquals(loop, Vectorizer(new DesktopCilRunner()).Rewrite(loop)), reason);
    }

    // ConstantTripLoopUnroller leaves no loop of a few iterations.
    [Theory]
    [InlineData(ConstantTripLoopUnroller.MaximumTrips, false)]
    [InlineData(ConstantTripLoopUnroller.MaximumTrips + 1, true)]
    public void ALoopOfAFixedNumberOfIterationsNeedsMoreThanAFew(int count, bool vectorized)
    {
        var loop = Assemble("ldarg 0; stloc 1; ldc 0; stloc 0; br start; :body; " + ElementOfTheList + "ldloc 0; ldc 1; add; stloc 0; " + SumTested +
            $":start; ldloc 0; ldc {count}; blt body; " + Exits);

        Assert.Equal(vectorized, !ReferenceEquals(loop, Vectorizer(new DesktopCilRunner()).Rewrite(loop)));
    }

    // The exception then comes from the line it came from.
    [Fact]
    public void ANullArrayIsLeftToTheLoopAsItWasWritten()
    {
        var code = Vectorizer(new DesktopCilRunner()).Rewrite(Assemble(OverAnArray(SumBody))).Instructions;

        var length = code.Select(static instruction => instruction.Operation).ToList().IndexOf(CilOperation.LoadArrayLength);
        Assert.Contains(Enumerable.Range(1, length - 1), index => code[index].Operation == CilOperation.BranchIfFalse &&
            code[index - 1] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: 6 } });
    }

    // It never gets past an element that does not match.
    [Fact]
    public void ALoopOverAnArrayThatStepsOnlyOnAMatchStaysAsItWas()
    {
        var loop = Assemble(OverAnArray(":body; ldloc 3; ldarg 3; ble start; ldloc 0; ldc 1; add; stloc 0; ldloc 4; ldloc 3; add; stloc 4; br start; ", "br body; "));

        Assert.Same(loop, Vectorizer(new DesktopCilRunner()).Rewrite(loop));
    }

    private static string OverAnArray(string body, string next = Next) => "ldarg 0; ldfld Items; stloc 6; ldarg 1; stloc 0; br start; " + body +
        ":start; ldloc 0; ldloc 6; ldlen; conv.i4; bge.un end; ldloc 6; ldloc 0; ldelem; stloc 3; " + next + Exits;

    private static object Outcome(Run run, NumberList? list, int start, int version)
    {
        try
        {
            return run(list, start, version, 10);
        }
        catch (Exception exception) when (exception is IndexOutOfRangeException or NullReferenceException)
        {
            return exception.GetType();
        }
    }

    private static (Run Original, Run Rewritten) Compile(string source)
    {
        var loop = Assemble(source);
        var runner = new DesktopCilRunner();
        var rewritten = Vectorizer(runner).Rewrite(loop);
        Assert.NotSame(loop, rewritten);
        return (runner.Compile<Run>(loop), runner.Compile<Run>(rewritten));
    }
}
