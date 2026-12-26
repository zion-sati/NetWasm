// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Splitting;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.Reach.FollowedPrograms;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Reach;

// The code after a call runs only once the call can end, which is found from nothing. Anything the analysis does not see to the
// end of may end.
public sealed class EndingCallTests
{
    private static readonly MethodInstanceModel Callee = Method(70, "Callee", Program, true, NoResult);
    private static readonly MethodInstanceModel After = Method(71, "After", Program, true, NoResult);
    private static readonly MethodInstanceModel Caught = Method(72, "Caught", Program, true, NoResult);
    private static readonly MethodInstanceModel Given = Method(73, "Given", Program, true, NoResult, Kind);

    // Main calls Callee, then After.
    private static readonly ManagedMethodBody CallsBoth =
        Body(Main, [], With(CilOperation.Call, Callee), With(CilOperation.Call, After), Op(CilOperation.Return));

    [Fact]
    public void CodeAfterACallThatOnlyThrowsDoesNotRun()
    {
        var found = Run(new View([CallsBoth, Throws(Callee), Returns(After)]));
        Assert.Equal(["Callee", "Main"], Names(found));
        var main = found.Methods.Single(static method => method.Body.Method == Main);
        Assert.Equal((true, false), (main.Runs[0], main.Ends(0)));
        Assert.Equal(0, main.Waiting[0]!.Offset);
        Assert.Equal([true, false], [main.Reaches(0, 0), main.Reaches(0, 1)]);
    }

    [Fact]
    public void CodeAfterACallThatCanReturnRuns()
    {
        var found = Run(new View([CallsBoth, Returns(Callee), Returns(After)]));
        Assert.Equal(["After", "Callee", "Main"], Names(found));
        Assert.True(found.Methods.Single(static method => method.Body.Method == Main).Ends(0));
    }

    // Each waits for the other, and nothing else lets either end: taking them to end would keep the code after the call.
    [Fact]
    public void MethodsThatOnlyCallEachOtherNeverEnd()
    {
        var other = Method(74, "Other", Program, true, NoResult);
        ManagedMethodBody[] bodies = [CallsBoth, Calls(Callee, other), Calls(other, Callee), Returns(After)];
        Assert.Equal(["Callee", "Main", "Other"], Names(Run(new View(bodies))));
        // One way out of the circle lets both end.
        var leaves = Body(other, [], With(CilOperation.LoadStaticField, StaticKind), To(CilOperation.BranchIfTrue, 3),
            Op(CilOperation.Return), With(CilOperation.Call, Callee), Op(CilOperation.Return));
        Assert.Equal(["After", "Callee", "Main", "Other"], Names(Run(new View([bodies[0], bodies[1], leaves, bodies[3]]))));
    }

    // Its only return is behind a value the program does not have.
    [Fact]
    public void AReturnNoValueLeadsToLetsNothingEnd()
    {
        static ManagedMethodBody[] Program(int value) =>
        [
            Body(Main, [], Number(value), With(CilOperation.Call, Given), With(CilOperation.Call, After), Op(CilOperation.Return)),
            Body(Given, [], At(CilOperation.LoadArgument, 0), Number(4), To(CilOperation.BranchIfEqual, 5),
                Op(CilOperation.LoadNull), Op(CilOperation.Throw), Op(CilOperation.Return)),
            Returns(After),
        ];
        Assert.Equal(["Given", "Main"], Names(Run(new View(Program(3)))));
        Assert.Equal(["After", "Given", "Main"], Names(Run(new View(Program(4)))));
    }

    // Each of these has a body that only throws, which is not what the call runs, or runs later.
    [Theory]
    [InlineData("runtime-async")]
    [InlineData("runtime-async body")]
    [InlineData("runtime-async body's method")]
    [InlineData("runtime-async resumer")]
    [InlineData("feature switch")]
    [InlineData("JSImport")]
    [InlineData("UnsafeAccessor")]
    [InlineData("intrinsic")]
    [InlineData("query")]
    [InlineData("no body")]
    public void ACallWhoseBodyIsNotWhatRunsMayEnd(string kind)
    {
        var plain = kind == "query" ? Method(75, ProgramFacts.Query, Program, true, NoResult) : Callee;
        var callee = plain with
        {
            Definition = kind switch
            {
                "runtime-async" => plain.Definition with { IsRuntimeAsync = true },
                "runtime-async body" => plain.Definition with { RuntimeAsyncBody = After.Definition.Key },
                "runtime-async body's method" => plain.Definition with { RuntimeAsyncBodyOf = After.Definition.Key },
                "runtime-async resumer" => plain.Definition with { RuntimeAsyncResumer = After.Definition.Key },
                "feature switch" => plain.Definition with { FeatureSwitch = "Switch" },
                "JSImport" => plain.Definition with { JSImport = new InteropImportDeclaration("answer", "Lib.m") },
                "UnsafeAccessor" => plain.Definition with { UnsafeAccessor = new UnsafeAccessorDeclaration(1, "Target", true, false) },
                _ => plain.Definition,
            },
        };
        ManagedMethodBody[] body = kind == "no body" ? [] : [Throws(callee)];
        var main = Body(Main, [], With(CilOperation.Call, callee), With(CilOperation.Call, After), Op(CilOperation.Return));
        Assert.Contains("After", Names(Run(new View([main, .. body, Returns(After)]), intrinsic: kind == "intrinsic" ? callee : null)));
    }

    // What a delegate or a function pointer was made with can only throw here, which the call does not show.
    [Fact]
    public void ACallThroughADelegateOrAFunctionPointerMayEnd()
    {
        var delegated = Body(Main, [], Op(CilOperation.LoadNull), Number(1), With(CilOperation.CallVirtual, Invoke), Op(CilOperation.Pop),
            With(CilOperation.Call, After), Op(CilOperation.Return));
        Assert.Contains("After", Names(Run(new View([delegated, Returns(After)]))));

        var pointed = Body(Main, [], With(CilOperation.LoadFunction, Callee),
            new(0, 1, CilOperation.CallIndirect, new CilOperand.CallSite(MethodSignatureModel.Create(CliValueKind.Void))),
            With(CilOperation.Call, After), Op(CilOperation.Return));
        Assert.Contains("After", Names(Run(new View([pointed, Throws(Callee), Returns(After)]))));
    }

    // A piece's lambda returns once the piece is loaded, whatever its body does: the stub in its place calls a method the program
    // has no answer for.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACallOfALazyPiecesStubMayEnd(bool returnsObject)
    {
        var lambda = Method(76, "Lambda", Program, true, returnsObject ? Node : NoResult);
        var unknown = Method(77, "Unknown", Program, true, AnyObject);
        var stubs = new CodeSplittingStubs(new HashSet<EntityKey> { lambda.Definition.Key }, unknown);
        var stub = Validated(lambda, new StubbingMethodBodyReader(new Bodies(Throws(lambda).Body), stubs).ReadMethodBody(lambda));
        CilInstruction[] drops = returnsObject ? [Op(CilOperation.Pop)] : [];
        var main = Body(Main, [], [With(CilOperation.Call, lambda), .. drops, With(CilOperation.Call, After), Op(CilOperation.Return)]);
        Assert.Contains("After", Names(Run(new View([main, stub, Returns(After)]), followsReferences: true)));
    }

    // A dispatched call ends once one target does whose receiver is made. Node's throws, and Leaf's returns.
    [Fact]
    public void ADispatchedCallEndsOnceATargetWithAReceiverDoes()
    {
        Assert.DoesNotContain("After", Names(Dispatch([Throws(Read), Returns(LeafRead, 1)], makesLeaf: false)));
        Assert.Contains("After", Names(Dispatch([Throws(Read), Returns(LeafRead, 1)], makesLeaf: true)));
        Assert.DoesNotContain("After", Names(Dispatch([Throws(Read), Throws(LeafRead)], makesLeaf: true)));
        Assert.Contains("After", Names(Dispatch([Returns(Read, 1), Throws(LeafRead)], makesLeaf: true)));
    }

    // A target without a body, an intrinsic, and one that gives a task may end; so may a site whose own method is an intrinsic,
    // whose code takes the call's place.
    [Fact]
    public void ATargetWhoseBodyIsNotWhatRunsMayEnd()
    {
        Assert.Contains("After", Names(Dispatch([], makesLeaf: false)));
        Assert.Contains("After", Names(Dispatch([Throws(Read), Throws(LeafRead)], makesLeaf: true, intrinsic: LeafRead)));
        Assert.Contains("After", Names(Dispatch([Throws(Read)], makesLeaf: false, intrinsic: Read)));
        var waits = LeafRead with { Definition = LeafRead.Definition with { IsRuntimeAsync = true } };
        Assert.Contains("After", Names(Dispatch([Throws(Read), Throws(waits)], makesLeaf: true, leaf: waits)));
    }

    // The program found no target list for a constrained or generic virtual call that names an interface's method: it has no body.
    [Fact]
    public void AVirtualCallWithoutKnownTargetsMayEnd()
    {
        var declared = Method(78, "Declared", Face, false, Kind);
        var main = Body(Main, [], Number(1), With(CilOperation.NewObject, Make), With(CilOperation.CallVirtual, declared), Op(CilOperation.Pop),
            With(CilOperation.Call, After), Op(CilOperation.Return));
        Assert.Contains("After", Names(Run(new View([main, Returns(Make), Returns(After)]))));
    }

    // The exception reaches the handler, which finds what was stored before the call and nothing that is stored after it.
    [Theory]
    [InlineData(CilExceptionRegionKind.Catch)]
    [InlineData(CilExceptionRegionKind.Finally)]
    [InlineData(CilExceptionRegionKind.Fault)]
    public void AHandlerRunsWithWhatWasStoredBeforeTheCall(CilExceptionRegionKind kind)
    {
        CilInstruction[] ends = kind == CilExceptionRegionKind.Catch ? [Op(CilOperation.Pop), To(CilOperation.Leave, 12)] : [Op(CilOperation.Nop), Op(CilOperation.EndFinally)];
        var main = Body(Main, [Kind], [new(kind, 0, 6, 6, 6, null, null) { CatchTypeIdentity = kind == CilExceptionRegionKind.Catch ? AnyObject : null }],
            Number(5), At(CilOperation.StoreLocal, 0), With(CilOperation.Call, Callee), Number(6), At(CilOperation.StoreLocal, 0), To(CilOperation.Leave, 12),
            ends[0], With(CilOperation.Call, Caught), At(CilOperation.LoadLocal, 0), With(CilOperation.StoreStaticField, StaticKind), Op(CilOperation.Nop), ends[1],
            Op(CilOperation.Return));
        var found = Run(new View([main, Throws(Callee), Returns(Caught)]), alwaysSet: true);
        Assert.Equal(["Callee", "Caught", "Main"], Names(found));
        Assert.Equal("{0, 5}", found.Graph.Values(NodeOf(StaticKind)).ToString());
        Assert.Equal("{0, 5-6}", Run(new View([main, Returns(Callee), Returns(Caught)]), alwaysSet: true).Graph.Values(NodeOf(StaticKind)).ToString());
    }

    // The filter is entered by the exception too, and its handler by the filter.
    [Fact]
    public void AFilterRunsForACallThatNeverEnds()
    {
        var main = Body(Main, [], [new(CilExceptionRegionKind.Filter, 0, 2, 5, 3, null, 2)],
            With(CilOperation.Call, Callee), To(CilOperation.Leave, 8),
            Op(CilOperation.Pop), Number(1), Op(CilOperation.EndFilter),
            Op(CilOperation.Pop), With(CilOperation.Call, Caught), To(CilOperation.Leave, 8), Op(CilOperation.Return));
        Assert.Contains("Caught", Names(Run(new View([main, Throws(Callee), Returns(Caught)]))));
    }

    // The callee gets its argument from the block's start, where the call is what the block waits for.
    [Fact]
    public void AnArgumentThatThePartBeforeTheCallPassesArrives()
    {
        var passes = Body(Take, [], At(CilOperation.LoadArgument, 0), With(CilOperation.Call, Given), Number(0), Op(CilOperation.Return));
        var main = Body(Main, [], Number(3), With(CilOperation.Call, Take), Op(CilOperation.Pop), Op(CilOperation.Return));
        var found = Run(new View([main, passes, Throws(Given)]));
        Assert.Equal("{3}", found.Graph.Values(ValueNodeKey.Parameter(Given, 0)).ToString());
    }

    // Everything before the call in its block runs: its stores, and the class constructor its type needs.
    [Fact]
    public void WhatComesBeforeTheCallRuns()
    {
        var classConstructor = Method(79, ".cctor", Program, true, NoResult);
        var main = Body(Main, [], Number(5), With(CilOperation.StoreStaticField, StaticKind), With(CilOperation.Call, Callee), Number(6),
            With(CilOperation.StoreStaticField, StaticKind), Op(CilOperation.Return));
        var found = Run(new View([main, Throws(Callee), Returns(classConstructor)]) { Entries = [classConstructor] }, alwaysSet: true);
        Assert.Equal([".cctor", "Callee", "Main"], Names(found));
        Assert.Equal("{5}", found.Graph.Values(NodeOf(StaticKind)).ToString());
    }

    // Box holds a struct that may change, which is no Node: a cast that gets nothing else throws.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void CodeAfterACastRunsOnceAValueItLetsThroughArrives(bool alsoPassesNull, bool runs)
    {
        var pair = CliTypeIdentity.Named(new("Values"), "Test", "Pair", true);
        var casts = Method(80, "Casts", Program, true, NoResult, AnyObject);
        CilInstruction[] another = alsoPassesNull ? [Op(CilOperation.LoadNull), With(CilOperation.Call, casts)] : [];
        var makePair = Method(81, ".ctor", pair, false, NoResult);
        var main = Body(Main, [], [.. another, With(CilOperation.NewObject, makePair), With(CilOperation.Box, pair), With(CilOperation.Call, casts), Op(CilOperation.Return)]);
        var body = Body(casts, [], At(CilOperation.LoadArgument, 0), With(CilOperation.CastClass, Node), Op(CilOperation.Pop), With(CilOperation.Call, After),
            Op(CilOperation.Return));
        Assert.Equal(runs, Names(Run(new View([main, body, Returns(After)]), followsReferences: true)).Contains("After"));
    }

    // Main makes a node, and a leaf where asked, reads the kind of the node through the dispatched call and calls After.
    private static ValueFlowResult Dispatch(ManagedMethodBody[] targets, bool makesLeaf, MethodInstanceModel? intrinsic = null, MethodInstanceModel? leaf = null)
    {
        CilInstruction[] makes = makesLeaf ? [With(CilOperation.NewObject, MakeLeaf), Op(CilOperation.Pop)] : [];
        var main = Body(Main, [], [.. makes, Number(1), With(CilOperation.NewObject, Make), Number(9), With(CilOperation.CallVirtual, Read), Op(CilOperation.Pop),
            With(CilOperation.Call, After), Op(CilOperation.Return)]);
        DispatchTargetModel[] models = [new(Node, Read), new(Leaf, leaf ?? LeafRead)];
        // A program that makes no leaf still has the code that would: nothing calls it.
        var maker = Method(82, "Maker", Program, true, NoResult);
        var neverRuns = Body(maker, [], With(CilOperation.NewObject, MakeLeaf), Op(CilOperation.Pop), Op(CilOperation.Return));
        return Run(new View([main, .. targets, neverRuns, Returns(Make), Returns(MakeLeaf), Returns(After)])
        { Targets = { [$"{Main.CanonicalName}@{makes.Length + 3}"] = new(models, models) } }, intrinsic: intrinsic);
    }

    private static ManagedMethodBody Throws(MethodInstanceModel method) => Body(method, [], Op(CilOperation.LoadNull), Op(CilOperation.Throw));

    private static ManagedMethodBody Returns(MethodInstanceModel method) => Body(method, [], Op(CilOperation.Return));

    private static ManagedMethodBody Returns(MethodInstanceModel method, int value) => Body(method, [], Number(value), Op(CilOperation.Return));

    private static ManagedMethodBody Calls(MethodInstanceModel method, MethodInstanceModel callee) =>
        Body(method, [], With(CilOperation.Call, callee), Op(CilOperation.Return));

    private static string[] Names(ValueFlowResult found) =>
        [.. found.Methods.Select(static method => method.Body.Method.Definition.Name).Order(StringComparer.Ordinal)];

    private sealed class Bodies(CilMethodBody body) : IMethodBodyReader
    {
        public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => body;

        public CilMethodBody ReadMethodBody(MethodInstanceModel method) => body;
    }
}
