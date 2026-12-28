// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// The core library's queries whose calls the compiler answers from a fact about the whole program:
// RuntimeAsync.ContextsMayChange (ContextChangeFactProgramReducer), Monitor.OwnershipObserved
// (MonitorOwnershipFactProgramReducer), and RuntimeMemberExecution.MembersMayChangeStructs and MembersMayChangeNullables
// (StructChangeFactProgramReducer).
// RuntimeMemberExecution.IsChangeableStruct is answered for its argument, by the value sets (StructBoxQueryReducer).
// Each returns true as written, an answer that stands only until the fact is
// known, so its body is not what its calls run (RunningBodyClassifier): an analysis that read the as-written true into a caller
// would keep that caller from ever seeing the fact's answer.
internal interface IProgramFactQueries
{
    bool IsQuery(MethodDefinitionModel method);
}

internal sealed class ProgramFactQueries(ITypeFinder types, IMethodRepository methods) : IProgramFactQueries
{
    // Each query's name and declaring type: a static method of the core library.
    private static readonly ImmutableDictionary<string, string> Queries = new Dictionary<string, string>
    {
        ["ContextsMayChange"] = "System.Runtime.CompilerServices.RuntimeAsync",
        ["IsChangeableStruct"] = "System.Runtime.CompilerServices.RuntimeMemberExecution",
        ["MembersMayChangeNullables"] = "System.Runtime.CompilerServices.RuntimeMemberExecution",
        ["MembersMayChangeStructs"] = "System.Runtime.CompilerServices.RuntimeMemberExecution",
        ["OwnershipObserved"] = "System.Threading.Monitor",
    }.ToImmutableDictionary(StringComparer.Ordinal);

    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ConcurrentDictionary<string, EntityKey> _keys = new(StringComparer.Ordinal);

    public bool IsQuery(MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        // A method of another name is none, so a query's type is looked up only once a method of its name is asked
        // about, as its reducer looks it up only once a program calls it.
        return method.IsStatic && Queries.TryGetValue(method.Name, out var type) &&
            _keys.GetOrAdd(method.Name, name => _types.FindType(type, "a fact that CoreLib asks of the program").Methods.Select(_methods.GetMethod)
                .Single(candidate => candidate.Name == name && candidate.IsStatic).Key) == method.Key;
    }
}
