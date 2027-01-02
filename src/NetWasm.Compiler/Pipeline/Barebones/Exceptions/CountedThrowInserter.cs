// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Pipeline.Barebones.Exceptions;

// Counts every throw of a method, ends one at every way out of each of its catches, and leaves one catch to each try.
internal sealed class CountedThrowInserter(
    ICilBodyLayout layout, IThrownExceptionMethodFinder methods, ICaughtThrowEnder catches, ICatchMerger clauses) : ICountedThrowInserter
{
    private readonly ICilBodyLayout _layout = layout ?? throw new ArgumentNullException(nameof(layout));
    private readonly IThrownExceptionMethodFinder _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ICaughtThrowEnder _catches = catches ?? throw new ArgumentNullException(nameof(catches));
    private readonly ICatchMerger _clauses = clauses ?? throw new ArgumentNullException(nameof(clauses));

    public CilMethodBody Insert(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // A body that stands for a member that was not found keeps what the compilation reports about it.
        if (body.MissingMember is not null || body.UndefinedAccessor is not null ||
            !body.ExceptionRegions.Any(IsCatch) && !body.Instructions.Any(IsThrow))
        {
            return body;
        }
        var library = _methods.Find();
        var draft = new CatchDraft(body);
        draft.Rewrite(body.Instructions[0].Offset, body.Instructions[^1].NextOffset, element => element is CilBodyElement.Instruction { Operation: CilOperation.Throw, Operand: not CilOperand.NeverRuns }
            ? [CilBodyElements.Call(library.Count) with { Source = element.Source }, element]
            : null);
        var catches = Enumerable.Range(0, body.ExceptionRegions.Length).Where(index => IsCatch(body.ExceptionRegions[index])).ToArray();
        // A handler inside another ends first: what it leaves for goes on through the outer one's release.
        foreach (var region in catches.OrderBy(index => body.ExceptionRegions[index].HandlerLength)) _catches.End(draft, region, library);
        foreach (var clauses in catches.GroupBy(index => (body.ExceptionRegions[index].TryOffset, body.ExceptionRegions[index].TryLength)))
        {
            if (TakesSome([.. clauses.Select(index => body.ExceptionRegions[index])])) _clauses.Merge(draft, [.. clauses], library);
        }
        // Where the code had nothing on the stack, there is the exception.
        return _layout.Lay(draft.ToDraft(),
            body.MethodInstance ?? throw new InvalidOperationException("A body that is read has its method's instance."), body.MaxStack + 1);
    }

    private static bool IsThrow(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.Throw, Operand: not CilOperand.NeverRuns };

    private static bool IsCatch(CilExceptionRegion region) => region.Kind is CilExceptionRegionKind.Catch or CilExceptionRegionKind.Filter;

    private static bool TakesSome(CilExceptionRegion[] clauses) => clauses.Length > 1 ||
        clauses[0].Kind == CilExceptionRegionKind.Filter || !CaughtTypes.TakesEvery(clauses[0].CatchTypeIdentity!);
}
