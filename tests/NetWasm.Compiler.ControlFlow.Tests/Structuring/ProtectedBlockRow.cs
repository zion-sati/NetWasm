// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

// A method with a row of protected blocks, each of which may go on past the next one: at the method's top level, in a
// loop, in a try, or in both.
internal static class ProtectedBlockRow
{
    internal static CilMethodBody Of(string way, string place, int count)
    {
        var il = new Il();
        var regions = new List<CilExceptionRegion>();
        var outerTry = place is "loop in try" or "try in loop in try";
        var loop = place.Contains("loop");
        var innerTry = place is "try" or "try in loop" or "try in loop in try";
        var outer = il.Count;
        il.Emit(CilOperation.Nop);
        if (loop) il.Emit(CilOperation.Branch, "Test");
        il.Label("Body");
        il.Emit(CilOperation.Nop);
        var inner = il.Count;
        for (var k = 0; k < count; k++) Statement(k);
        il.Label("L" + count);
        il.Emit(CilOperation.Nop);
        if (innerTry)
        {
            il.Emit(CilOperation.Leave, "Next");
            Catch(inner, "Next");
        }
        il.Label("Next");
        il.Emit(CilOperation.Nop);
        il.Label("Test");
        if (loop) Condition("Body");
        il.Label("Out");
        il.Emit(CilOperation.Nop);
        if (outerTry)
        {
            il.Emit(CilOperation.Leave, "After");
            Catch(outer, "After");
        }
        il.Label("After");
        il.Emit(CilOperation.Nop);
        il.Label("Finish");
        il.Emit(CilOperation.LoadInt32, 0);
        il.Emit(CilOperation.Return);
        return il.Body([.. regions]);

        void Condition(string target)
        {
            il.Emit(CilOperation.LoadLocal, new CilOperand.Index(0));
            il.Emit(CilOperation.BranchIfTrue, target);
        }
        void Catch(int start, string target)
        {
            var end = il.Count;
            il.Emit(CilOperation.Pop);
            il.Emit(CilOperation.Leave, target);
            regions.Add(new(CilExceptionRegionKind.Catch, start, end - start, end, il.Count - end, TypeKey, null));
        }
        void Statement(int k)
        {
            var skip = "L" + Math.Min(k + (way == "skip far" ? 3 : 2), count);
            il.Label("L" + k);
            il.Emit(CilOperation.Nop);
            if (way == "inner loop skip")
            {
                il.Emit(CilOperation.Branch, "T" + k);
                il.Label("B" + k);
                il.Emit(CilOperation.Nop);
            }
            var start = il.Count;
            il.Emit(CilOperation.LoadInt32, 1);
            il.Emit(CilOperation.LoadLocal, new CilOperand.Index(0));
            il.Emit(CilOperation.Divide);
            il.Emit(CilOperation.Pop);
            if (way != "catch skips") Leave(skip, "S");
            if (way == "skip return") Leave("Finish", "R");
            if (way == "skip continue") Leave(loop ? "Test" : "After", "C");
            if (way == "skip break") Leave(loop ? "Out" : "After", "C");
            il.Emit(CilOperation.Leave, "A" + k);
            Catch(start, way == "catch skips" ? skip : "A" + k);
            il.Label("A" + k);
            il.Emit(CilOperation.Nop);
            if (way == "inner loop skip")
            {
                il.Label("T" + k);
                Condition("B" + k);
                il.Emit(CilOperation.Nop);
            }
            void Leave(string target, string name)
            {
                Condition(name + "Not" + k);
                il.Emit(CilOperation.Leave, target);
                il.Label(name + "Not" + k);
                il.Emit(CilOperation.Nop);
            }
        }
    }
}
