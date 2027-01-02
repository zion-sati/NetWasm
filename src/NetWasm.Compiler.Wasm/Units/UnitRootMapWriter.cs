// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.InteropServices;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// Writes a method's root map as its unit keeps it: little-endian words, with every map in the
/// order the analysis produced it, so a restored map enumerates as the analyzed one did.
/// </summary>
internal static class UnitRootMapWriter
{
    public static ImmutableArray<byte> Write(MethodRootMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        var writer = new ArrayBufferWriter<byte>(256);
        Word(writer, map.Slots.Count);
        foreach (var (source, slot) in map.Slots)
        {
            Root(writer, source);
            Word(writer, slot);
        }
        Word(writer, map.Safepoints.Count);
        foreach (var (offset, safepoint) in map.Safepoints)
        {
            Word(writer, offset);
            Word(writer, safepoint.IlOffset);
            Roots(writer, safepoint.Roots);
            Roots(writer, safepoint.ConstructorCallRoots);
            Roots(writer, safepoint.Deferrable);
            Word(writer, safepoint.IdleTargets.Count);
            foreach (var target in safepoint.IdleTargets.Order(StringComparer.Ordinal)) Text(writer, target);
        }
        Word(writer, map.AnchorPlan.Anchors.Length);
        foreach (var anchor in map.AnchorPlan.Anchors)
        {
            Word(writer, (int)anchor.Location.Kind);
            Word(writer, anchor.Location.Index);
            Text(writer, anchor.BackingType.CanonicalName);
        }
        Word(writer, map.AnchorPlan.Assignments.Count);
        foreach (var (offset, assignments) in map.AnchorPlan.Assignments)
        {
            Word(writer, offset);
            Word(writer, assignments.Length);
            foreach (var assignment in assignments)
            {
                switch (assignment)
                {
                    case StackStorageAnchorAssignment.Capture capture:
                        Word(writer, 0);
                        Word(writer, capture.Anchor);
                        Word(writer, capture.EvaluationStackSlot);
                        break;
                    case StackStorageAnchorAssignment.Copy copy:
                        Word(writer, 1);
                        Word(writer, copy.Anchor);
                        Word(writer, copy.Source);
                        break;
                    case StackStorageAnchorAssignment.Clear clear:
                        Word(writer, 2);
                        Word(writer, clear.Anchor);
                        Word(writer, 0);
                        break;
                    default:
                        throw new NotSupportedException($"Unknown anchor assignment {assignment.GetType().Name}.");
                }
            }
        }
        Word(writer, map.UnrecordedStores.Count);
        foreach (var offset in map.UnrecordedStores.Order()) Word(writer, offset);
        return [.. writer.WrittenSpan];
    }

    private static void Word(ArrayBufferWriter<byte> writer, int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(writer.GetSpan(4), value);
        writer.Advance(4);
    }

    private static void Text(ArrayBufferWriter<byte> writer, string text)
    {
        Word(writer, text.Length);
        writer.Write(MemoryMarshal.AsBytes(text.AsSpan()));
    }

    private static void Root(ArrayBufferWriter<byte> writer, RootSource source)
    {
        Word(writer, (int)source.Kind);
        Word(writer, source.Index);
        Word(writer, source.ByteOffset);
    }

    private static void Roots(ArrayBufferWriter<byte> writer, ImmutableArray<RootSource> roots)
    {
        Word(writer, roots.Length);
        foreach (var root in roots) Root(writer, root);
    }
}
