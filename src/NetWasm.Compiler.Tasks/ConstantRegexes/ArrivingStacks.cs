// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// The stacks that jumps bring to places further on in the body, merged where several arrive at one.
internal sealed class ArrivingStacks(IReadOnlyDictionary<int, object?[]> handlers)
{
    private readonly Dictionary<int, object?[]> _stacks = new(handlers);

    internal void Add(int target, ConstantStack stack)
    {
        if (!_stacks.TryGetValue(target, out var earlier))
        {
            _stacks[target] = stack.Save();
            return;
        }
        var merged = new ConstantStack();
        merged.Restore(earlier);
        merged.Merge(stack.Save());
        _stacks[target] = merged.Save();
    }

    // Null where nothing arrives.
    internal object?[]? Take(int offset) => _stacks.Remove(offset, out var stack) ? stack : null;
}
