// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

// Which locals and arguments the code after an instruction may read before it writes them: what a suspension at that
// instruction must keep. Conservative where control is not explicit: every instruction in a protected block may
// continue at its handler or filter, the end of a finally or fault handler at any leave target, and a local or
// argument with an address that may be read through anywhere stays live everywhere. An address used and dropped by the
// instruction consuming it reads the value there, or writes it in full (CilAddressUses).
internal sealed class CilLiveness
{
    private readonly Dictionary<int, int> _positions;
    private readonly BitArray _exposedLocals;
    private readonly BitArray _exposedArguments;
    private readonly int _locals;
    // The variables live after each recorded position: locals by index, arguments after them.
    private readonly Dictionary<int, HashSet<int>> _liveAfter;

    internal CilLiveness(Dictionary<int, int> positions, BitArray exposedLocals, BitArray exposedArguments, int locals,
        Dictionary<int, HashSet<int>> liveAfter)
    {
        _positions = positions;
        _exposedLocals = exposedLocals;
        _exposedArguments = exposedArguments;
        _locals = locals;
        _liveAfter = liveAfter;
    }

    // Live after the instruction at the offset.
    internal bool LocalLiveAfter(int offset, int local) =>
        _exposedLocals[local] || LiveSet(offset).Contains(local);

    internal bool ArgumentLiveAfter(int offset, int argument) =>
        _exposedArguments[argument] || LiveSet(offset).Contains(_locals + argument);

    // The locals and the arguments live after the instruction at the offset, each in ascending order.
    internal (int[] Locals, int[] Arguments) LiveAfter(int offset)
    {
        var live = LiveSet(offset);
        var locals = new List<int>();
        var arguments = new List<int>();
        for (var local = 0; local < _exposedLocals.Length; local++)
        {
            if (_exposedLocals[local]) locals.Add(local);
        }
        for (var argument = 0; argument < _exposedArguments.Length; argument++)
        {
            if (_exposedArguments[argument]) arguments.Add(argument);
        }
        foreach (var variable in live)
        {
            if (variable < _locals) locals.Add(variable);
            else arguments.Add(variable - _locals);
        }
        locals.Sort();
        arguments.Sort();
        return ([.. locals.Distinct()], [.. arguments.Distinct()]);
    }

    private HashSet<int> LiveSet(int offset) =>
        _liveAfter.TryGetValue(_positions[offset], out var live)
            ? live
            : throw new InvalidOperationException($"Liveness after IL_{offset:x4} was not recorded.");
}
