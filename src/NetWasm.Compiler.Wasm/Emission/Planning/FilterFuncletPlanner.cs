// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

// Numbers the module's filter functions from 1, in the order the methods' exception groups hold them: one per filter of
// a method. A protected block whose handler continues the loop around it can be laid out more than once, each time as a
// group of its own. Its filter's code is the same in each, as no protected block can begin in a filter, so they share it.
internal sealed class FilterFuncletPlanner(
    IExceptionGroupEnumerator exceptionGroups,
    IStructuredExceptionGroupKeyFactory exceptionGroupKeys) : IFilterFuncletPlanner
{
    private readonly IExceptionGroupEnumerator _exceptionGroups =
        exceptionGroups ?? throw new ArgumentNullException(nameof(exceptionGroups));
    private readonly IStructuredExceptionGroupKeyFactory _exceptionGroupKeys =
        exceptionGroupKeys ?? throw new ArgumentNullException(nameof(exceptionGroupKeys));

    public FilterFuncletPlan Plan(IEnumerable<StructuredMethodEmission> methods)
    {
        ArgumentNullException.ThrowIfNull(methods);
        var funclets = ImmutableArray.CreateBuilder<FilterFunclet>();
        var ids = new Dictionary<ExceptionClauseKey, int>();
        foreach (var emission in methods.Where(emission => HasFilter(emission.Method)))
        {
            var idsByFilter = new Dictionary<int, int>();
            foreach (var (key, clause) in FilterClauses(emission.Method))
            {
                var filter = clause.FilterOffset!.Value;
                if (!idsByFilter.TryGetValue(filter, out var id))
                {
                    id = funclets.Count + 1;
                    idsByFilter.Add(filter, id);
                    funclets.Add(new(id, emission.Identity, emission.Method, clause));
                }
                ids.Add(key, id);
            }
        }
        return new(funclets.ToImmutable(), ids);
    }

    private IEnumerable<(ExceptionClauseKey Key, StructuredExceptionClause Clause)> FilterClauses(StructuredMethod method) =>
        from groupId in _exceptionGroups.Enumerate(method)
        from entry in method.ExceptionGroups[groupId].Clauses.Select((clause, index) => (Clause: clause, Index: index))
        where IsFilter(entry.Clause)
        select (new ExceptionClauseKey(_exceptionGroupKeys.Create(method, groupId), entry.Index), entry.Clause);

    private static bool HasFilter(StructuredMethod method) =>
        method.ExceptionGroups.Values.Any(group => group.Clauses.Any(IsFilter));

    private static bool IsFilter(StructuredExceptionClause clause) => clause.Kind == CilExceptionRegionKind.Filter;
}
