// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Mono.Cecil;

namespace NetWasm.FastEdits.Rewriting;

/// <summary>Moves the lines of a method whose code stayed the same.</summary>
internal static class MethodLineCopier
{
    public static void Copy(MethodDefinition from, MethodDefinition into, bool isRewritten)
    {
        var (now, before) = (from.DebugInformation.SequencePoints, into.DebugInformation.SequencePoints);
        // The step gave the method other code: without lines, or with other ones.
        if (before.Count == 0) return;
        if (now.Count != before.Count) throw new BuildNeededException($"The lines of {into.FullName} moved, and a later step of the build rewrites it.");
        for (var i = 0; i < now.Count; i++)
        {
            // Another file with the same code, for one.
            if (now[i].Document.Url != before[i].Document.Url) throw new BuildNeededException($"{into.FullName} is in another file.");
            // The same code can be split into other statements. In a method that the step rewrote, the offsets are its own.
            if (!isRewritten && now[i].Offset != before[i].Offset) throw new BuildNeededException($"The statements of {into.FullName} begin elsewhere in its code.");
            before[i].StartLine = now[i].StartLine;
            before[i].StartColumn = now[i].StartColumn;
            before[i].EndLine = now[i].EndLine;
            before[i].EndColumn = now[i].EndColumn;
        }
    }
}
