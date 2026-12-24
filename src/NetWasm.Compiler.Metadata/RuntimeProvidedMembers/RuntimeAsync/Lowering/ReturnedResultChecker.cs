// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.RuntimeAsyncAwaits;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class ReturnedResultChecker : IReturnedResultChecker
{
    private readonly IRuntimeAsyncSuspensionFacts _suspensions;

    public ReturnedResultChecker(IRuntimeAsyncSuspensionFacts suspensions)
    {
        _suspensions = suspensions ?? throw new ArgumentNullException(nameof(suspensions));
    }

    // A non-virtual method that cannot suspend (so a call of it is Normal or Direct, and every direct await of it takes
    // the Completed path) whose Task's result is a reference. Its callers ask the same of it, so the two agree. On the
    // direct path the method's Task<T> return value is the T itself: a calling convention the lowering alone produces and
    // consumes, which CoreLib passes as an object (CompleteReturning returns it, TakeReturned takes it), so no C# re-types
    // a T as a Task<T>.
    public bool Check(MethodInstanceModel method) =>
        !method.Definition.IsVirtual && !_suspensions.CanSuspend(method) &&
        Shape(method.Signature.ReturnSignatureType) is (ResultShape.TaskOfResult, { IsValueType: false });
}
