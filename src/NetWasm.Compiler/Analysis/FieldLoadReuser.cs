// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IFieldLoadReuser
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A field read again while it still holds the value an earlier read found
// takes that value from a local instead: `this._m[this._j] = k` after
// `this._m[this._i] - this._m[this._j]` reads _m and _j once. The read is a
// local or argument's field (`ldloc s; ldfld f`) or a static field, of a value
// that is no struct. It is available where every path to it reads it after
// the last thing that could change it: a store to the field of any object, a
// store to the slot, a call other than a pure Math one, a store through an
// address, a store to another field or place where either it or the read goes
// through a managed pointer, which may see the other's memory as another type
// (FieldLoadEffect.Overwrites), or, for statics, a first access to another type's statics, whose
// initializer may run. Slots whose address the method takes and fields whose
// address it takes are left alone. A handler or filter begins knowing nothing
// available, as does the target of a leave out of a finally, whose stores and
// calls the graph's edge skips (ExceptionalFlowFinder), and a filter's reads,
// which run in a funclet with locals of its own, are neither reused nor kept.
// A store makes the value it stores available as a read does, when its object
// is a slot's (`this.length = at + 1; ... this.length`) or the field is
// static, and the field holds the stored value unchanged: a 4- or 8-byte
// integer, a native integer or pointer, or a reference. Every read or store of
// a field that a later read reuses keeps its value in the field's local, and
// the reuse loads the local. A loop that starts with a read has it read ahead of
// the loop as well where that spares every iteration its own
// (LoopEntryReadAdder).
internal sealed class FieldLoadReuser(
    IFieldLoadPlanner planner,
    ILoopEntryReadAdder loopReads,
    IFieldLoadCacheWriter writer,
    bool enabled) : IFieldLoadReuser
{
    private readonly IFieldLoadPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly ILoopEntryReadAdder _loopReads = loopReads ?? throw new ArgumentNullException(nameof(loopReads));
    private readonly IFieldLoadCacheWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        var plan = _loopReads.Add(_planner.Plan(body));
        return plan.Reused.Count == 0 ? body : _writer.Write(plan.Body, plan.Reads, plan.Stores, plan.Reused);
    }
}
