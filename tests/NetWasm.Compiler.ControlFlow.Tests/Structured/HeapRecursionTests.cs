// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

public sealed class HeapRecursionTests
{
    // Each call returns what its callee returned plus one, so the result counts the calls.
    [Fact]
    public void RunReturnsWhatTheCallReturnsAfterItsCalleesReturn()
    {
        var calls = new HeapRecursion<int>();

        Assert.Equal(10_000, calls.Run(Count(calls, 10_000)));
    }

    // A finished call runs to its end, its finally blocks included, before its caller resumes, as a returning frame
    // does.
    [Fact]
    public void AFinishedCallRunsToItsEndBeforeItsCallerResumes()
    {
        var calls = new HeapRecursion<int>();
        var events = new List<string>();

        calls.Run(Caller(calls, events));

        Assert.Equal(["callee returns", "callee ends", "caller resumes with 7"], events);
    }

    [Fact]
    public void ACallThatEndsWithoutReturningFails()
    {
        var calls = new HeapRecursion<int>();

        Assert.Equal(
            "A heap-recursive call ended without returning a value.",
            Assert.Throws<InvalidOperationException>(() => calls.Run(EndsWithoutReturning())).Message);
    }

    [Fact]
    public void ACallThatGoesOnAfterReturningFails()
    {
        var calls = new HeapRecursion<int>();

        Assert.Equal(
            "A heap-recursive call went on after returning a value.",
            Assert.Throws<InvalidOperationException>(() => calls.Run(GoesOnAfterReturning())).Message);
    }

    // An exception leaves every call it passes through, innermost first, each running its finally blocks.
    [Fact]
    public void AnExceptionLeavesEveryCallInnermostFirst()
    {
        var calls = new HeapRecursion<int>();
        var left = new List<int>();

        Assert.Throws<InvalidOperationException>(() => calls.Run(Throws(calls, 3, left)));

        Assert.Equal([0, 1, 2, 3], left);
    }

    private static IEnumerable<HeapCall<int>> Count(HeapRecursion<int> calls, int depth)
    {
        if (depth == 0)
        {
            yield return HeapCall.Return(0);
            yield break;
        }
        yield return HeapCall.Call(Count(calls, depth - 1));
        yield return HeapCall.Return(calls.Result + 1);
    }

    private static IEnumerable<HeapCall<int>> Caller(HeapRecursion<int> calls, List<string> events)
    {
        yield return HeapCall.Call(Callee(events));
        events.Add($"caller resumes with {calls.Result}");
        yield return HeapCall.Return(0);
    }

    private static IEnumerable<HeapCall<int>> Callee(List<string> events)
    {
        try
        {
            events.Add("callee returns");
            yield return HeapCall.Return(7);
        }
        finally
        {
            events.Add("callee ends");
        }
    }

    private static IEnumerable<HeapCall<int>> EndsWithoutReturning()
    {
        yield break;
    }

    private static IEnumerable<HeapCall<int>> GoesOnAfterReturning()
    {
        yield return HeapCall.Return(1);
        yield return HeapCall.Return(2);
    }

    private static IEnumerable<HeapCall<int>> Throws(HeapRecursion<int> calls, int depth, List<int> left)
    {
        try
        {
            if (depth == 0)
            {
                throw new InvalidOperationException("The innermost call throws.");
            }
            yield return HeapCall.Call(Throws(calls, depth - 1, left));
            yield return HeapCall.Return(calls.Result);
        }
        finally
        {
            left.Add(depth);
        }
    }
}
