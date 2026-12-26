// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

/// <summary>Starts one reachability closure's generic-cycle bookkeeping.</summary>
internal interface IGenericCycleSessionFactory
{
    IGenericCycleSession Create();
}

/// <summary>One closure's record of how method instantiations grow along the methods that lead to them.</summary>
internal interface IGenericCycleSession
{
    /// <summary>
    /// Records a newly discovered method instance, reached from the named instances already recorded, and returns the
    /// body that replaces it when its instantiation has grown past the limit along a generic cycle; otherwise null.
    /// </summary>
    CilMethodBody? Admit(MethodInstanceModel method, IEnumerable<string> parents);
}

// A generic cycle is a method that, through the methods it reaches, comes back to its own definition with a larger
// instantiation. PLINQ's SortQueryOperator<T, TKey>.CreateOrderedEnumerable<TKey2> allocates a
// SortQueryOperator<T, Pair<TKey, TKey2>>, whose CreateOrderedEnumerable then answers the same dispatch with a larger
// one; Join's partition keys grow the same way through IPartitionedStreamRecipient<T>.Receive<TKey>. A closed world
// cannot tell how many times the program goes round, so the closure would never end. As Native AOT does, the growth
// is cut at a depth and a breadth: an instance that has grown more than Limit times along its discovery chain, or a
// grown instance past the first Breadth of its method definition, gets a body that throws TypeLoadException, and the
// build warns (NW1021, as Native AOT's IL3054). The program compiles, and only one that really reaches such an instance
// fails, when it does. Native AOT throws at the call that would make an instantiation nest a type more than four
// times, so a program runs here whatever it runs there: the instances four levels deep compile, and only the call that
// grows past them throws. Breadth matters where arguments grow
// independently: Join's Receive grows in its left and right keys, whose combinations multiply at each level, and every
// binary operator in a program multiplies them again. Discovery runs level by level, so the shallow instances real
// programs reach come first. An instantiation the code writes out, however deep, is not reached by growing and is
// never cut. Growth means the new instantiation is larger and built from the earlier one: one of its type arguments
// properly contains the earlier argument in the same position (Pair<TKey, TKey2> contains TKey), or the two share a
// generic or array part (Join builds ConcatKey<Pair<A, B>, C> from ConcatKey<A, B>). A larger, unrelated one is not:
// an async ValueTask<int> method awaiting an async ValueTask<GeneratedTestCase[]> one reaches
// AsyncValueTaskMethodBuilder<TResult>.Start<TStateMachine> again with a larger instantiation, and counting that cut
// ordinary async code once a program had sixteen such calls. Growth also counts only in the type parameters the
// method's own code names, the members and types its instructions use, as a cycle carries an instantiation onward only
// through those. AsyncTaskMethodBuilder<TResult>.Start<TStateMachine> never names TResult, so a builder for (T,
// Exception) reached after one for T (as a generic asynchronous API does for every T it is used with) has
// not grown through Start. A method whose body cannot be read counts every parameter, as before.
internal sealed class GenericCycleSessionFactory(
    ITypeFinder typeFinder,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols,
    INamedParameterReader parameters,
    int limit = GenericCycleSessionFactory.DefaultLimit,
    int breadth = GenericCycleSessionFactory.DefaultBreadth) : IGenericCycleSessionFactory
{
    /// <summary>How many times an instantiation may grow along a cycle; an instance grown further is cut.</summary>
    public const int DefaultLimit = 4;

    /// <summary>How many grown instances of one method definition are compiled before the rest are cut.</summary>
    public const int DefaultBreadth = 16;

    private readonly ITypeFinder _typeFinder = typeFinder ?? throw new ArgumentNullException(nameof(typeFinder));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances =
        methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly INamedParameterReader _parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
    private readonly int _limit = limit >= 0
        ? limit
        : throw new ArgumentOutOfRangeException(nameof(limit), limit, "The generic cycle limit must not be negative.");
    private readonly int _breadth = breadth > 0
        ? breadth
        : throw new ArgumentOutOfRangeException(nameof(breadth), breadth, "The generic cycle breadth must be positive.");

    public IGenericCycleSession Create() => new GenericCycleSession(
        _parameters,
        new InstantiationGrowthDetector(),
        new GenericRecursionBodyWriter(
            new MethodDisplayNamer(new TypeDisplayNamer()),
            new RecursionExceptionResolver(_typeFinder, _methods, _methodInstances, _symbols),
            _limit,
            _breadth),
        _limit,
        _breadth);
}
