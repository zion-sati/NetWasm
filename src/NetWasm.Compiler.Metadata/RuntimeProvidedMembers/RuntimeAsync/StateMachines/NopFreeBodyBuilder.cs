// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// Nops would split the shapes the rewrites match: Debug IL has them for its sequence points and pads each access to a
// local past the 255th with two (`stloc 255; nop; nop; ldloca 255; nop; nop`), and the rewritten body keeps no source
// offsets for them to carry. A branch to one goes to the instruction after it. The decoder enters a try that IL branches
// into through a nop just before it, which must stay outside.
internal sealed class NopFreeBodyBuilder(ICilBodyLayout layout) : INopFreeBodyBuilder
{
    private readonly ICilBodyLayout _layout = layout ?? throw new ArgumentNullException(nameof(layout));

    public CilMethodBody Build(MethodInstanceModel method, CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var boundaries = new HashSet<int>();
        foreach (var region in body.ExceptionRegions)
        {
            boundaries.Add(region.TryOffset);
            boundaries.Add(region.TryOffset + region.TryLength);
            boundaries.Add(region.HandlerOffset);
            boundaries.Add(region.HandlerOffset + region.HandlerLength);
            if (region.FilterOffset is { } filter) boundaries.Add(filter);
        }
        var removed = new HashSet<int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operation == CilOperation.Nop && !boundaries.Contains(instructions[index].NextOffset))
                removed.Add(instructions[index].Offset);
        }
        if (removed.Count == 0) return body;
        var reading = CilBodyDrafts.Read(body);
        var offsets = new Dictionary<CilBodyLabel, int>(ReferenceEqualityComparer.Instance);
        foreach (var (offset, label) in reading.Labels) offsets[label] = offset;
        var elements = new List<CilBodyElement>(reading.Draft.Elements.Length);
        var at = -1;
        foreach (var element in reading.Draft.Elements)
        {
            if (element is CilBodyElement.Mark mark) at = offsets[mark.Label];
            else if (element is CilBodyElement.Instruction { Operation: CilOperation.Nop } && removed.Contains(at)) continue;
            elements.Add(element);
        }
        return _layout.Lay(reading.Draft with { Elements = [.. elements] }, method, body.MaxStack);
    }
}
