// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Structured = NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Diagnostics;

internal sealed class CompilerStructuredMethodFormatter : ICompilerStructuredMethodFormatter
{
    public string FormatStructure(Structured.StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var text = new StringBuilder();
        if (method.RejectedLayout is { } reason)
        {
            text.Append("  dispatched, no layout in place: ").AppendLine(reason);
        }
        // The structured code's nesting is held in a heap stack (HeapRecursion): each sequence and group is written by
        // an iterator that yields the writes it needs.
        new Structured.HeapRecursion<ValueTuple>().Run(WriteSequence(
            text,
            method,
            method.Body,
            "  ",
            []));
        return text.ToString().ReplaceLineEndings("\n");
    }

    private static IEnumerable<Structured.HeapCall<ValueTuple>> WriteSequence(
        StringBuilder text,
        Structured.StructuredMethod method,
        Structured.StructuredSequence sequence,
        string indent,
        HashSet<Structured.StructuredExceptionGroupId> writtenGroups)
    {
        foreach (var region in sequence.Regions)
        {
            switch (region)
            {
                case Structured.StructuredCode code:
                    text.Append(indent).Append("block IL_")
                        .Append(Hex(method.Blocks[code.Occurrence.Block].StartOffset))
                        .Append(" role=")
                        .Append(code.Occurrence.Role)
                        .Append(" leave=")
                        .Append(code.Occurrence.LeaveContinuation?.Value.ToString(
                            CultureInfo.InvariantCulture) ?? "none")
                        .AppendLine();
                    break;
                case Structured.StructuredSwitch table:
                    text.Append(indent).Append("switch IL_")
                        .Append(Hex(method.Blocks[table.Head.Block].StartOffset))
                        .Append(" to ")
                        .AppendJoin(", ", table.Cases.Append(table.Default)
                            .Select(target => "IL_" + Hex(method.Blocks[target].StartOffset)))
                        .AppendLine();
                    break;
                case Structured.StructuredIf conditional:
                    text.Append(indent).Append("if IL_")
                        .Append(Hex(method.Blocks[conditional.Condition.Block].StartOffset))
                        .AppendLine();
                    yield return Structured.HeapCall.Call(WriteSequence(
                        text, method, conditional.WhenTrue, indent + "  true ", writtenGroups));
                    yield return Structured.HeapCall.Call(WriteSequence(
                        text, method, conditional.WhenFalse, indent + "  false ", writtenGroups));
                    break;
                case Structured.StructuredLoop { Condition: null } loop:
                    text.Append(indent).AppendLine("loop unconditional");
                    yield return Structured.HeapCall.Call(WriteSequence(text, method, loop.Body, indent + "  ", writtenGroups));
                    break;
                case Structured.StructuredLoop { Condition: { } condition } loop:
                    text.Append(indent).Append("loop IL_")
                        .Append(Hex(method.Blocks[condition.Block].StartOffset)).AppendLine();
                    yield return Structured.HeapCall.Call(WriteSequence(text, method, loop.Body, indent + "  ", writtenGroups));
                    yield return Structured.HeapCall.Call(WriteSequence(
                        text, method, loop.ContinueBody, indent + "  continue ", writtenGroups));
                    yield return Structured.HeapCall.Call(WriteSequence(text, method, loop.ExitBody, indent + "  exit ", writtenGroups));
                    break;
                case Structured.StructuredPostTestLoop loop:
                    text.Append(indent).Append("post-loop IL_")
                        .Append(Hex(method.Blocks[loop.Condition.Block].StartOffset)).AppendLine();
                    yield return Structured.HeapCall.Call(WriteSequence(text, method, loop.Body, indent + "  body ", writtenGroups));
                    yield return Structured.HeapCall.Call(WriteSequence(
                        text, method, loop.ContinueBody, indent + "  continue ", writtenGroups));
                    yield return Structured.HeapCall.Call(WriteSequence(text, method, loop.ExitBody, indent + "  exit ", writtenGroups));
                    break;
                case Structured.StructuredExceptionRegion exception:
                    var group = method.ExceptionGroups[exception.Group];
                    text.Append(indent).Append("exception-region try=IL_")
                        .Append(Hex(group.TryOffset))
                        .Append(" fallthrough=")
                        .Append(exception.FallthroughContinuation?.Value.ToString(
                            CultureInfo.InvariantCulture) ?? "none")
                        .AppendLine();
                    yield return Structured.HeapCall.Call(WriteGroup(text, method, exception.Group, indent + "  ", writtenGroups));
                    break;
                case Structured.StructuredDispatcher dispatcher:
                    text.Append(indent).Append("dispatcher entry=")
                        .Append(dispatcher.EntryBlock?.Value).Append(" blocks=")
                        .AppendJoin(',', dispatcher.Blocks.Select(block =>
                            $"{block.Occurrence.Block.Value}@IL_{Hex(method.Blocks[block.Occurrence.Block].StartOffset)}:" +
                            $"{block.Occurrence.Role}:" +
                            $"{block.Occurrence.LeaveContinuation?.Value.ToString(CultureInfo.InvariantCulture) ?? "none"}"))
                        .AppendLine();
                    foreach (var exit in dispatcher.Exits)
                    {
                        text.Append(indent).Append("  exit block=")
                            .Append(exit.Target.Value).AppendLine();
                        yield return Structured.HeapCall.Call(WriteSequence(text, method, exit.Body, indent + "    ", writtenGroups));
                    }
                    break;
                case Structured.StructuredLabeledBlock labeled:
                    text.Append(indent).Append("labeled-block next=")
                        .Append(labeled.Next.Value).AppendLine();
                    yield return Structured.HeapCall.Call(WriteSequence(text, method, labeled.Body, indent + "  ", writtenGroups));
                    break;
                case Structured.StructuredLabeledLoop labeled:
                    text.Append(indent).Append("labeled-loop header=")
                        .Append(labeled.Header.Value).AppendLine();
                    yield return Structured.HeapCall.Call(WriteSequence(text, method, labeled.Body, indent + "  ", writtenGroups));
                    break;
                case Structured.StructuredLabelBranch branch:
                    text.Append(indent).Append("label-branch block=")
                        .Append(branch.Target.Value).AppendLine();
                    break;
                case Structured.StructuredLoopBreak:
                    text.Append(indent).AppendLine("break");
                    break;
                case Structured.StructuredLoopContinue:
                    text.Append(indent).AppendLine("continue");
                    break;
                case Structured.StructuredDispatcherContinue dispatcherContinue:
                    text.Append(indent).Append("dispatcher-continue block=")
                        .Append(dispatcherContinue.Target.Value).AppendLine();
                    break;
            }
        }

        yield return Structured.HeapCall.Return(default(ValueTuple));
    }

    private static IEnumerable<Structured.HeapCall<ValueTuple>> WriteGroup(
        StringBuilder text,
        Structured.StructuredMethod method,
        Structured.StructuredExceptionGroupId groupId,
        string indent,
        HashSet<Structured.StructuredExceptionGroupId> writtenGroups)
    {
        if (!writtenGroups.Add(groupId))
        {
            text.Append(indent).AppendLine("group already described");
            yield return Structured.HeapCall.Return(default(ValueTuple));
            yield break;
        }
        var group = method.ExceptionGroups[groupId];
        foreach (var part in group.ProtectedParts)
        {
            switch (part)
            {
                case Structured.StructuredExceptionCode code:
                    text.Append(indent).AppendLine("protected code");
                    yield return Structured.HeapCall.Call(WriteSequence(text, method, code.Body, indent + "  ", writtenGroups));
                    break;
                case Structured.StructuredNestedExceptionGroup nested:
                    var nestedGroup = method.ExceptionGroups[nested.Group];
                    text.Append(indent).Append("nested try=IL_")
                        .Append(Hex(nestedGroup.TryOffset)).AppendLine();
                    yield return Structured.HeapCall.Call(WriteGroup(text, method, nested.Group, indent + "  ", writtenGroups));
                    break;
            }
        }
        foreach (var clause in group.Clauses)
        {
            text.Append(indent).Append("handler ")
                .Append(clause.Kind).AppendLine();
            if (clause.FilterBody is not null)
            {
                yield return Structured.HeapCall.Call(WriteSequence(
                    text, method, clause.FilterBody, indent + "  filter ", writtenGroups));
            }
            yield return Structured.HeapCall.Call(WriteSequence(text, method, clause.HandlerBody, indent + "  ", writtenGroups));
        }
        foreach (var continuation in group.NormalContinuations)
        {
            text.Append(indent).Append("continuation IL_")
                .Append(Hex(continuation.TargetOffset)).AppendLine();
            yield return Structured.HeapCall.Call(WriteSequence(text, method, continuation.Body, indent + "  ", writtenGroups));
        }

        yield return Structured.HeapCall.Return(default(ValueTuple));
    }

    private static string Hex(int value) =>
        value.ToString("x4", CultureInfo.InvariantCulture);
}
