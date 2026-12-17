// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structured;

// Runs a recursive computation on a heap stack instead of the thread's. Each recursive method is an iterator: it
// yields HeapCall.Call(callee) where it would call itself and reads Result when it resumes, and it ends by yielding
// HeapCall.Return(value), after which it yields nothing more: it is resumed once more, to run to its end (its finally
// blocks), before its caller resumes. Code keeps its recursive shape and order, while the nesting (as deep as the
// structured code's, which the browser compiler walks on the engine's stack) costs a heap object a level, not a stack
// frame.
internal sealed class HeapRecursion<TResult>
{
    private readonly Stack<IEnumerator<HeapCall<TResult>>> _calls = new();

    // The value the last finished call returned.
    public TResult Result { get; private set; } = default!;

    // Runs the call and everything it calls, and returns what it returns. A method may run another computation
    // through it; that one is done when this returns.
    internal TResult Run(IEnumerable<HeapCall<TResult>> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        var floor = _calls.Count;
        _calls.Push(call.GetEnumerator());
        try
        {
            while (_calls.Count > floor)
            {
                var current = _calls.Peek();
                if (!current.MoveNext())
                {
                    throw new InvalidOperationException("A heap-recursive call ended without returning a value.");
                }

                var step = current.Current;
                if (step.Callee is { } callee)
                {
                    _calls.Push(callee.GetEnumerator());
                }
                else
                {
                    using var finished = _calls.Pop();
                    if (finished.MoveNext())
                    {
                        throw new InvalidOperationException("A heap-recursive call went on after returning a value.");
                    }
                    Result = step.Value;
                }
            }
        }
        catch
        {
            // An exception leaves every call it passes through, innermost first, as it would leave their frames: each
            // runs its finally blocks.
            while (_calls.Count > floor)
            {
                _calls.Pop().Dispose();
            }
            throw;
        }

        return Result;
    }
}

// A call a heap-recursive method makes, or the value it returns (HeapRecursion).
internal readonly record struct HeapCall<TResult>(IEnumerable<HeapCall<TResult>>? Callee, TResult Value);

internal static class HeapCall
{
    public static HeapCall<TResult> Call<TResult>(IEnumerable<HeapCall<TResult>> callee)
    {
        ArgumentNullException.ThrowIfNull(callee);
        return new(callee, default!);
    }

    public static HeapCall<TResult> Return<TResult>(TResult value) => new(null, value);
}
