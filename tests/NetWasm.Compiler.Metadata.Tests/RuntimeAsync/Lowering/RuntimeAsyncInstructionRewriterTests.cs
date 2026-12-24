// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncInstructionRewriterTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();
    private readonly Steps _steps = new();
    private static readonly CilBodyElement Nop = CilBodyElements.Op(CilOperation.Nop) with { Source = 5 };

    private RuntimeAsyncInstructionRewriter Rewriter(bool marks = false) =>
        new(() => _members, _steps, _steps, _steps, _steps, marks);

    [Fact]
    public void DropsAnInstructionAnAwaitFused() =>
        Assert.Empty(Rewriter().Rewrite(Request() with { Calls = Calls(dropped: [3]) }, Nop, 3));

    [Fact]
    public void AsksWhicheverOverrideRunsToTakeAVirtualCall()
    {
        var elements = Rewriter().Rewrite(Request() with { Calls = Calls(virtualCalls: [3]) }, Nop, 3);

        Assert.Equal(["Call CallDirectVirtual", "Nop"], Text(elements));
        Assert.Same(Nop, elements[1]);
    }

    [Fact]
    public void EmitsADirectCallOfTheCallee()
    {
        var callee = Method("Callee");
        var call = CilBodyElements.Call(callee);

        var elements = Rewriter().Rewrite(Request() with { Calls = Calls(direct: [3]) }, call, 3);

        Assert.Equal(["Call Direct"], Text(elements));
        Assert.Equal(new(callee, (CilBodyElement.Instruction)call), _steps.DirectSite);
    }

    // The direct offset of a call that was not a call of a method is left to the rest of the rewriting.
    [Fact]
    public void KeepsAnInstructionAtADirectOffsetThatCallsNothing() =>
        Assert.Same(Nop, Assert.Single(Rewriter().Rewrite(Request() with { Calls = Calls(direct: [3]) }, Nop, 3)));

    [Fact]
    public void TakesTheResultOfACompletingAwaitAtOnce()
    {
        var completed = Site(1, 3);
        var request = Request() with
        {
            Split = new([], new Dictionary<int, RuntimeAsyncSite> { [3] = completed }),
        };

        Assert.Equal(["Call Completing"], Text(Rewriter().Rewrite(request, Nop, 3)));
        Assert.Same(completed, _steps.Completed);
        Assert.Equal(5, _steps.Source);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void SuspendsAtAnAwaitAndOutlinesThatPathOutsideLoops(bool marks, bool inLoop, bool outlined)
    {
        var site = Site(1, 3);
        var frame = new CilBodyLocal(Class("Frame"));
        var request = Request();
        request = request with
        {
            SiteAt = new Dictionary<int, RuntimeAsyncSite> { [3] = site },
            Frames = new(Class("Frame"), [], []),
            Frame = frame,
            Dispatch = request.Dispatch with { InLoops = new HashSet<int>(inLoop ? [3] : []) },
        };

        var elements = Rewriter(marks).Rewrite(request, Nop, 3);

        Assert.Equal(["Call Await"], Text(elements));
        var await = _steps.Request!;
        Assert.Same(site, await.Site);
        Assert.Same(frame, await.Frame);
        Assert.Same(request.Frames, await.Frames);
        Assert.Same(request.Locals, await.Locals);
        Assert.Equal(outlined, await.Outlined);
        Assert.Equal(5, await.Source);
        Assert.Equal(["Call Return"], Text(await.SuspensionReturn));
        Assert.IsType<CilBodyElement.SuspensionReturn>(_steps.Leave);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeavesToTheCompletionExitInsteadOfReturning(bool hasResult)
    {
        var request = Request() with { Locals = Locals(hasResult) };
        var returns = CilBodyElements.Op(CilOperation.Return) with { Source = 8 };

        var elements = Rewriter().Rewrite(request, returns, 3);

        string[] stored = hasResult ? ["StoreLocal result"] : [];
        Assert.Equal([.. stored, "Leave completion"],
            Text(elements, ((object?)request.Locals.Result ?? new object(), "result"), (request.Exits.Completion, "completion")));
        Assert.All(elements, element => Assert.Equal(8, element.Source));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    [InlineData(5, false)]
    public void SendsABranchBackToNestedStartsToTheInnermost(int offset, bool moved)
    {
        CilBodyLabel target = new(), innermost = new();
        var request = Request();
        request = request with
        {
            Dispatch = request.Dispatch with
            {
                Entries = request.Dispatch.Entries with
                {
                    InnermostStarts = new Dictionary<CilBodyLabel, (CilBodyLabel Label, int Start, int End)>
                    {
                        [target] = (innermost, 2, 5),
                    },
                },
            },
        };

        var elements = Rewriter().Rewrite(request, CilBodyElements.Branch(CilOperation.Branch, target), offset);

        Assert.Equal([moved ? "Branch innermost" : "Branch target"],
            Text(elements, (target, "target"), (innermost, "innermost")));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Func<IRuntimeAsyncMemberResolver> members = () => _members;

        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncInstructionRewriter(null!, _steps, _steps, _steps, _steps, false));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncInstructionRewriter(members, null!, _steps, _steps, _steps, false));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncInstructionRewriter(members, _steps, null!, _steps, _steps, false));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncInstructionRewriter(members, _steps, _steps, null!, _steps, false));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncInstructionRewriter(members, _steps, _steps, _steps, null!, false));
    }

    private sealed class Steps : IRuntimeAsyncDirectSiteEmitter, IRuntimeAsyncCompletingAwaitEmitter,
        IRuntimeAsyncAwaitEmitter, IRuntimeAsyncSuspensionReturnEmitter
    {
        public RuntimeAsyncDirectSite? DirectSite { get; private set; }

        public RuntimeAsyncSite? Completed { get; private set; }

        public int? Source { get; private set; }

        public RuntimeAsyncAwaitRequest? Request { get; private set; }

        public CilBodyElement? Leave { get; private set; }

        public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncDirectSite site)
        {
            DirectSite = site;
            return Step("Direct");
        }

        public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site, int? source)
        {
            (Completed, Source) = (site, source);
            return Step("Completing");
        }

        public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncAwaitRequest request)
        {
            Request = request;
            return Step("Await");
        }

        public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncMethod method, RuntimeAsyncLocals locals, CilBodyElement leave)
        {
            Leave = leave;
            return Step("Return");
        }

        private static ImmutableArray<CilBodyElement> Step(string name) => [CilBodyElements.Call(Method(name))];
    }
}
