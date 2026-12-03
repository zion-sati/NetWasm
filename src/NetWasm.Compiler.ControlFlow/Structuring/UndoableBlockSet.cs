// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// A set of block indices whose additions inside a scope are undone when the scope ends, in time proportional to them.
internal sealed class UndoableBlockSet : IReadOnlySet<int>
{
    private readonly HashSet<int> _blocks = [];
    private readonly Stack<List<int>> _scopes = new();

    public int Count => _blocks.Count;

    public bool Add(int block)
    {
        if (!_blocks.Add(block)) return false;
        if (_scopes.TryPeek(out var added)) added.Add(block);
        return true;
    }

    // Until the returned scope is disposed, additions are recorded; disposing removes them. Scopes nest.
    public IDisposable Scope()
    {
        var added = new List<int>();
        _scopes.Push(added);
        return new Undo(this, added);
    }

    public bool Contains(int item) => _blocks.Contains(item);

    public bool IsProperSubsetOf(IEnumerable<int> other) => _blocks.IsProperSubsetOf(other);

    public bool IsProperSupersetOf(IEnumerable<int> other) => _blocks.IsProperSupersetOf(other);

    public bool IsSubsetOf(IEnumerable<int> other) => _blocks.IsSubsetOf(other);

    public bool IsSupersetOf(IEnumerable<int> other) => _blocks.IsSupersetOf(other);

    public bool Overlaps(IEnumerable<int> other) => _blocks.Overlaps(other);

    public bool SetEquals(IEnumerable<int> other) => _blocks.SetEquals(other);

    public IEnumerator<int> GetEnumerator() => _blocks.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private sealed class Undo(UndoableBlockSet set, List<int> added) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (!ReferenceEquals(set._scopes.Peek(), added))
                throw new InvalidOperationException("Block set scopes must end innermost first.");
            set._scopes.Pop();
            set._blocks.ExceptWith(added);
        }
    }
}
