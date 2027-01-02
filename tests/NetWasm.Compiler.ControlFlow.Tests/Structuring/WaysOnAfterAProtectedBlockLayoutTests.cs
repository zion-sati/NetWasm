// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// Where the code goes on after a protected block that its try and its catch, or several leaves, leave for different places.
public sealed class WaysOnAfterAProtectedBlockLayoutTests
{
    private static readonly string[] Ways =
    [
        "a loop or its end", "a loop whose catch breaks out of it", "a loop left past its end", "code that joins or ends",
        "code that ends or runs on", "a dispatched loop or a return", "a dispatched loop or code after it",
        "code that returns or runs on", "code that returns or two ways that meet", "a loop its catch leaves past the code after it",
        "a loop left for the return in the loop after it",
    ];

    public static TheoryData<string, bool, bool, bool> Places()
    {
        var places = new TheoryData<string, bool, bool, bool>();
        foreach (var way in Ways)
        {
            foreach (var labels in new[] { false, true })
            {
                places.Add(way, false, false, labels);
                places.Add(way, true, false, labels);
                places.Add(way, false, true, labels);
                places.Add(way, true, true, labels);
            }
        }
        return places;
    }

    [Theory]
    [MemberData(nameof(Places))]
    public void TheCodeIsLaidOutInPlace(string way, bool inLoop, bool inTry, bool labels)
    {
        var il = new Il();
        var regions = new List<CilExceptionRegion>();
        il.Label("Start");
        il.Emit(CilOperation.Nop);
        var start = il.Count;
        Way(way);
        il.Label("End");
        il.Emit(CilOperation.Nop);
        if (inTry)
        {
            il.Emit(CilOperation.Leave, "After");
            Catch(start, "After");
            il.Label("After");
            il.Emit(CilOperation.Nop);
        }
        if (inLoop) Condition("Start");
        il.Label("Finish");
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

        void Catch(int tryStart, string target)
        {
            var end = il.Count;
            il.Emit(CilOperation.Pop);
            il.Emit(CilOperation.Leave, target);
            regions.Add(new(CilExceptionRegionKind.Catch, tryStart, end - tryStart, end, il.Count - end, TypeKey, null));
        }

        void Protected(string next, string caught, params string[] others)
        {
            var own = il.Count;
            Throwing();
            foreach (var other in others)
            {
                Condition("Not" + other + own);
                il.Emit(CilOperation.Leave, other);
                il.Label("Not" + other + own);
                il.Emit(CilOperation.Nop);
            }
            il.Emit(CilOperation.Leave, next);
            Catch(own, caught);
        }

        void Way(string code)
        {
            switch (code)
            {
                case "a loop or its end":
                    Protected("Test", "Caught");
                    il.Label("Body");
                    Throwing();
                    il.Label("Test");
                    Condition("Body");
                    il.Emit(CilOperation.Branch, "End");
                    il.Label("Caught");
                    il.Emit(CilOperation.Nop);
                    break;
                case "a loop whose catch breaks out of it":
                    Protected("Before", "Caught");
                    il.Label("Before");
                    il.Emit(CilOperation.Branch, "Test");
                    il.Label("Body");
                    il.Emit(CilOperation.Nop);
                    Protected("Next", "Out");
                    il.Label("Next");
                    il.Emit(CilOperation.Nop);
                    il.Emit(CilOperation.Branch, "Test");
                    il.Label("Out");
                    il.Emit(CilOperation.Nop);
                    il.Emit(CilOperation.Branch, "Left");
                    il.Label("Test");
                    Condition("Body");
                    il.Label("Left");
                    il.Emit(CilOperation.Nop);
                    il.Emit(CilOperation.Branch, "End");
                    il.Label("Caught");
                    il.Emit(CilOperation.Nop);
                    break;
                case "a loop left past its end":
                    il.Emit(CilOperation.Branch, "Test");
                    il.Label("Body");
                    il.Emit(CilOperation.Nop);
                    Protected("End", "Caught");
                    il.Label("Caught");
                    Condition("End");
                    il.Emit(CilOperation.Branch, "InnerTest");
                    il.Label("InnerBody");
                    Condition("Next");
                    Throwing();
                    il.Label("InnerTest");
                    Condition("InnerBody");
                    Throwing();
                    il.Label("Next");
                    Throwing();
                    il.Label("Test");
                    Condition("Body");
                    Throwing();
                    break;
                case "code that joins or ends":
                    Protected("First", "Second", "Third");
                    il.Label("First");
                    Throwing();
                    il.Emit(CilOperation.Branch, "Met");
                    il.Label("Second");
                    il.Emit(CilOperation.Nop);
                    il.Emit(CilOperation.Branch, "Met");
                    il.Label("Third");
                    Ends();
                    il.Label("Met");
                    il.Emit(CilOperation.Nop);
                    Protected("End", "End");
                    break;
                case "code that ends or runs on":
                    Protected("First", "Second");
                    il.Label("First");
                    Ends();
                    il.Label("Second");
                    il.Emit(CilOperation.Nop);
                    Protected("End", "End");
                    break;
                case "a dispatched loop or a return":
                    DispatchedLoop();
                    il.Emit(CilOperation.Branch, "End");
                    il.Label("Out");
                    Ends();
                    break;
                case "a dispatched loop or code after it":
                    DispatchedLoop();
                    il.Label("Out");
                    Throwing();
                    break;
                case "code that returns or runs on":
                    Protected("First", "Second");
                    il.Label("First");
                    Returns();
                    il.Label("Second");
                    il.Emit(CilOperation.Nop);
                    Protected("End", "End");
                    break;
                case "code that returns or two ways that meet":
                    Protected("First", "Second", "Third");
                    il.Label("First");
                    Returns();
                    il.Label("Second");
                    il.Emit(CilOperation.Nop);
                    Protected("Third", "Third");
                    il.Label("Third");
                    il.Emit(CilOperation.Nop);
                    Protected("End", "End");
                    break;
                case "a loop its catch leaves past the code after it":
                    il.Emit(CilOperation.Branch, "Test");
                    il.Label("Body");
                    Condition("InRange");
                    Ends();
                    il.Label("InRange");
                    il.Emit(CilOperation.Nop);
                    Protected("Next", "Past");
                    il.Label("Next");
                    Throwing();
                    il.Label("Test");
                    Condition("Body");
                    Throwing();
                    il.Label("Past");
                    il.Emit(CilOperation.Nop);
                    Protected("End", "End");
                    break;
                case "a loop left for the return in the loop after it":
                    il.Emit(CilOperation.Branch, "Test");
                    il.Label("Body");
                    il.Emit(CilOperation.Nop);
                    Protected("Next", "Next", "Past", "Finish");
                    il.Label("Next");
                    il.Emit(CilOperation.Nop);
                    il.Label("Test");
                    Condition("Body");
                    Throwing();
                    il.Label("Past");
                    il.Emit(CilOperation.Branch, "PastTest");
                    il.Label("PastBody");
                    Condition("PastTest");
                    Returns();
                    il.Label("PastTest");
                    Condition("PastBody");
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(code));
            }
        }

        // It is entered at two places, and its protected block leaves for each of them or out of it.
        void DispatchedLoop()
        {
            Condition("Second");
            il.Label("First");
            Throwing();
            Protected("Second", "First", "Out");
            il.Label("Second");
            Throwing();
            Condition("First");
        }

        // It goes on to the method's end, past the code after it.
        void Returns()
        {
            Throwing();
            il.Emit(inTry ? CilOperation.Leave : CilOperation.Branch, "Finish");
        }

        // It throws, which ends the code in a try as well.
        void Ends()
        {
            il.Emit(CilOperation.LoadNull);
            il.Emit(CilOperation.Throw);
        }
    }
}
