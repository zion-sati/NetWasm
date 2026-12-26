// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones;

// C# calls CoreLib for code that names no method, as `a + b` calls String.Concat, and the line to change is the program's.
// A CoreLib site that no call of the program reaches directly, as a virtual call may, stays as it is.
internal sealed class LibrarySiteAttributor(ICalledMethodResolverFactory calledMethods) : ILibrarySiteAttributor
{
    private readonly ICalledMethodResolverFactory _calledMethods =
        calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public ImmutableArray<BarebonesSite> Attribute(ImmutableArray<BarebonesSite> sites, ProgramReachability program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var library = sites.ToLookup(static site => IsLibrary(site.Method));
        if (!library[true].Any())
            return sites;
        var resolver = _calledMethods.Create(program.Methods, program.MethodInstances, program.Symbols);
        var calls = program.Program.Methods.Values.Concat(program.Program.ConstructedMethods.Values)
            .SelectMany(body => LibraryCalls(body, resolver)).ToArray();
        var byCaller = calls.Where(static call => IsLibrary(call.Caller))
            .ToLookup(static call => call.Caller.CanonicalName, static call => call.Called.CanonicalName, StringComparer.Ordinal);
        var causes = Causes(library[true], calls);
        // A new object of a CoreLib class is the program's own site already, so its constructor's sites add none.
        var own = library[false].Select(static site => (site.Method.CanonicalName, site.Construct.SourceOffset)).ToHashSet();
        var needing = calls.Where(call => !IsLibrary(call.Caller) && causes.ContainsKey(call.Called.CanonicalName)).ToArray();
        var reached = Closure(needing.Select(static call => call.Called.CanonicalName), byCaller);
        return
        [
            .. library[false],
            .. needing.Where(call => !own.Contains((call.Caller.CanonicalName, call.SourceOffset)))
                .Select(call => new BarebonesSite(call.Caller, new(call.SourceOffset,
                    $"a call of {program.Symbols.Format(call.Called.Definition)}, which has {causes[call.Called.CanonicalName]}"))),
            .. library[true].Where(site => !reached.Contains(site.Method.CanonicalName)),
        ];
    }

    // The construct each CoreLib method that has one, or leads to one through CoreLib's own calls, is refused for.
    private static Dictionary<string, string> Causes(IEnumerable<BarebonesSite> sites, LibraryCall[] calls)
    {
        var callers = calls.Where(static call => IsLibrary(call.Caller))
            .ToLookup(static call => call.Called.CanonicalName, static call => call.Caller.CanonicalName, StringComparer.Ordinal);
        var causes = new Dictionary<string, string>(StringComparer.Ordinal);
        var waiting = new Queue<string>();
        foreach (var site in sites)
        {
            if (causes.TryAdd(site.Method.CanonicalName, site.Construct.Description))
                waiting.Enqueue(site.Method.CanonicalName);
        }
        while (waiting.TryDequeue(out var called))
        {
            foreach (var caller in callers[called].Where(caller => causes.TryAdd(caller, causes[called])))
                waiting.Enqueue(caller);
        }
        return causes;
    }

    // The methods and every one that their calls lead to.
    private static HashSet<string> Closure(IEnumerable<string> methods, ILookup<string, string> calls)
    {
        var reached = methods.ToHashSet(StringComparer.Ordinal);
        var waiting = new Queue<string>(reached);
        while (waiting.TryDequeue(out var caller))
        {
            foreach (var called in calls[caller].Where(reached.Add))
                waiting.Enqueue(called);
        }
        return reached;
    }

    private static IEnumerable<LibraryCall> LibraryCalls(ManagedMethodBody body, ICalledMethodResolver resolver) =>
        from instruction in body.Body.Instructions
        let called = resolver.Resolve(instruction)
        where called is not null && IsLibrary(called)
        select new LibraryCall(body.Method, instruction.SourceOffset, called);

    private static bool IsLibrary(MethodInstanceModel method) => CoreLibrary.Declares(method.Definition.DeclaringType);

    private readonly record struct LibraryCall(MethodInstanceModel Caller, int SourceOffset, MethodInstanceModel Called);
}
