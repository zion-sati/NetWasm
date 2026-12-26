// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// The evaluation stack of a method body read in order, holding the constants and null for every other value.
internal sealed class ConstantStack
{
    private readonly List<object?> _values = [];

    public int Count => _values.Count;

    public void Push(IEnumerable<object?> values) => _values.AddRange(values);

    public object? Peek() => _values.Count == 0 ? null : _values[^1];

    // The top values, the last pushed one last.
    public object?[] Pop(int count)
    {
        var taken = Math.Min(count, _values.Count);
        var values = new object?[count];
        _values.CopyTo(_values.Count - taken, values, count - taken, taken);
        _values.RemoveRange(_values.Count - taken, taken);
        return values;
    }

    public object?[] Save() => [.. _values];

    public void Restore(IEnumerable<object?> values)
    {
        _values.Clear();
        _values.AddRange(values);
    }

    // Where two paths meet, a slot is a constant only if both leave the same one.
    public void Merge(object?[] other)
    {
        if (other.Length != _values.Count)
            throw new BadImageFormatException("Two paths of a method body meet with different stacks.");
        for (var index = 0; index < other.Length; index++)
            if (!Equals(_values[index], other[index]))
                _values[index] = null;
    }
}
