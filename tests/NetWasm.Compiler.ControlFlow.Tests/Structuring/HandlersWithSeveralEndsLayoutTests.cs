// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// try { } finally { if (left) endfinally; ... endfinally; }
// An async method's finally starts this way: it has nothing to do where the method was only left to wait. An endfinally may
// stand anywhere in its handler, so such a handler needs no dispatcher.
public sealed class HandlersWithSeveralEndsLayoutTests
{
    private static readonly string[] Places =
        ["alone", "before code", "before a loop", "in a loop", "in a loop tested last", "in arms", "before a try", "in a nested handler", "left from a catch"];

    public static TheoryData<string, CilExceptionRegionKind, bool, bool> Handlers()
    {
        var handlers = new TheoryData<string, CilExceptionRegionKind, bool, bool>();
        foreach (var place in Places)
        {
            foreach (var kind in new[] { CilExceptionRegionKind.Finally, CilExceptionRegionKind.Fault })
            {
                handlers.Add(place, kind, false, false);
                handlers.Add(place, kind, true, false);
                handlers.Add(place, kind, false, true);
                handlers.Add(place, kind, true, true);
            }
        }
        return handlers;
    }

    [Theory]
    [MemberData(nameof(Handlers))]
    public void TheHandlerIsLaidOutInPlace(string place, CilExceptionRegionKind kind, bool inLoop, bool labels)
    {
        var il = new Il();
        var regions = new List<CilExceptionRegion>();
        il.Label("Start");
        il.Emit(CilOperation.Nop);
        Protected(kind, () => Handler(place));
        if (inLoop) Condition("Start");
        il.Emit(CilOperation.LoadInt32, 0);
        il.Emit(CilOperation.Return);

        var method = new ValidatedStructuredMethodBuilderFactory()
            .Create(dispatcherElimination: labels ? DispatcherEliminationPolicy.Reducible : DispatcherEliminationPolicy.Disabled)
            .Build(Validate(il.Body([.. regions])));

        Assert.Null(method.RejectedLayout);

        void Condition(string target)
        {
            il.Emit(CilOperation.LoadLocal, new CilOperand.Index(0));
            il.Emit(CilOperation.BranchIfTrue, target);
        }

        // It divides, so it may throw.
        void Throwing()
        {
            il.Emit(CilOperation.LoadInt32, 1);
            il.Emit(CilOperation.LoadLocal, new CilOperand.Index(0));
            il.Emit(CilOperation.Divide);
            il.Emit(CilOperation.Pop);
        }

        void Protected(CilExceptionRegionKind protection, Action handler)
        {
            var after = "After" + il.Count;
            var start = il.Count;
            Throwing();
            il.Emit(CilOperation.Leave, after);
            var end = il.Count;
            handler();
            regions.Add(new(protection, start, end - start, end, il.Count - end,
                protection == CilExceptionRegionKind.Catch ? TypeKey : null, null));
            il.Label(after);
            il.Emit(CilOperation.Nop);
        }

        void EarlyEnd()
        {
            var on = "On" + il.Count;
            Condition(on);
            il.Emit(CilOperation.EndFinally);
            il.Label(on);
            il.Emit(CilOperation.Nop);
        }

        void Handler(string code)
        {
            var own = il.Count;
            switch (code)
            {
                case "before code":
                    EarlyEnd();
                    Throwing();
                    break;
                case "before a loop":
                    EarlyEnd();
                    Loop(own, static () => { });
                    break;
                case "in a loop":
                    Loop(own, EarlyEnd);
                    Throwing();
                    break;
                case "in a loop tested last":
                    il.Label("Again" + own);
                    EarlyEnd();
                    Throwing();
                    Condition("Again" + own);
                    break;
                case "in arms":
                    Condition("Other" + own);
                    EarlyEnd();
                    Throwing();
                    il.Emit(CilOperation.EndFinally);
                    il.Label("Other" + own);
                    EarlyEnd();
                    break;
                case "before a try":
                    EarlyEnd();
                    Protected(CilExceptionRegionKind.Finally, () => il.Emit(CilOperation.EndFinally));
                    Throwing();
                    break;
                case "in a nested handler":
                    EarlyEnd();
                    Protected(CilExceptionRegionKind.Finally, () => Handler("before a loop"));
                    break;
                case "left from a catch":
                    Protected(CilExceptionRegionKind.Catch, () =>
                    {
                        il.Emit(CilOperation.Pop);
                        Condition("Further" + own);
                        il.Emit(CilOperation.Leave, "Ended" + own);
                        il.Label("Further" + own);
                        il.Emit(CilOperation.Leave, "Rest" + own);
                    });
                    il.Emit(CilOperation.Branch, "Rest" + own);
                    il.Label("Ended" + own);
                    il.Emit(CilOperation.EndFinally);
                    il.Label("Rest" + own);
                    Throwing();
                    break;
            }
            il.Emit(CilOperation.EndFinally);
        }

        void Loop(int own, Action body)
        {
            il.Emit(CilOperation.Branch, "Head" + own);
            il.Label("Body" + own);
            body();
            Throwing();
            il.Label("Head" + own);
            Condition("Body" + own);
        }
    }
}
