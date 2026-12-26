// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.RuntimeAsync;

// RuntimeAsync.ContextsMayChange answers whether the program can change an ambient context: true as written, false over
// the whole program once no reachable code writes AmbientContextChanges.Made. Each call of it then loads that answer, and
// the code it decides folds: with false a direct await calls its callee's separate body with no request, and an entry
// runs a direct call's body with no catch (RuntimeAsyncDirectSiteEmitter, RuntimeAsyncEntryBuilder); with true those
// paths go and the request and the catch stay. It needs the program to have stopped growing, as any fact about every
// write does, so it runs with the optimizations, after the reductions that reach new code. An analysis held to a whole
// program's answers (IProgramFactRecorder.Held) loads that program's answer instead.
internal sealed class ContextChangeFactProgramReducer(
    IFieldWriteCollector writes,
    ITypeFinder types,
    IFieldRepository fields,
    IProgramQueryCallFinder callers,
    IProgramQueryAnswerer answers,
    IProgramFactRecorder facts) : IReachableProgramReducer
{
    private readonly IFieldWriteCollector _writes = writes ?? throw new ArgumentNullException(nameof(writes));
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IProgramQueryCallFinder _callers = callers ?? throw new ArgumentNullException(nameof(callers));
    private readonly IProgramQueryAnswerer _answers = answers ?? throw new ArgumentNullException(nameof(answers));
    private readonly IProgramFactRecorder _facts = facts ?? throw new ArgumentNullException(nameof(facts));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        // A program asks only through the lowering's code, so one that asks has the core library's members.
        var asking = _callers.Find(program);
        if (asking.IsEmpty) return ImmutableDictionary<string, CilMethodBody>.Empty;
        var answer = _facts.Held?.ContextsMayChange ?? _writes.Collect(program, roots).Contains(Made());
        _facts.Record(new ContextChangeAnswered(answer));
        return _answers.Answer(asking, answer);
    }

    private EntityKey Made() => _types.FindType("System.Threading.AmbientContextChanges", "a runtime async method").Fields.Select(_fields.GetField)
        .ContractMember(field => field.Name == "Made", "System.Threading.AmbientContextChanges", "Made").Key;
}
