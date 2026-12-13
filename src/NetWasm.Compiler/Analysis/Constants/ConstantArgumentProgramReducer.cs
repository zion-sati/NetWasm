// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Replaces a parameter every caller passes the same constant with that constant. A virtual call's callers are its
// dispatch sites' (each passes its arguments to every target the site lists); a site sharing the object dispatch body,
// a call on object's own methods, a constrained call left unresolved or a site the program no longer lists leaves its
// targets open, as do methods called other than from IL (exports, callbacks, descriptors, generated callers). A span
// parameter every caller passes empty answers its Length and IsEmpty reads: a number type's TryFormat that an object
// hole calls with no format then keeps only its default format, not every format's parser. Where the direct callers pass
// one of a few integer constants, or pass on a parameter of their own that holds one, a switch on the parameter keeps
// only those cases: ThrowHelper.GetArgumentName's switch over every ExceptionArgument then keeps the names a program's
// reachable throws pass, so a program carries only their strings, not every one CoreLib has. A rewrite folds branches
// and calls, which can leave the callee's own calls passing constants, so the reducer takes its rewritten bodies'
// analyses (through the closure's memo, which the next closure then reuses) and goes round again until no method
// changes: one reduction instead of a closure rebuild per call level. Callers the rewrites made unreachable still
// count until the closure drops them, so a later reduction may find more; it never finds fewer. A reference parameter
// every caller passes one that is not null (a new object or array, a literal, or such a parameter of its own) has its
// tests against null decided, so an exception's `message ?? SR.Default` keeps neither the default nor its string where
// every throw passes a message, and a constructor's `?? throw new ArgumentNullException()` its throw where every caller
// passes what it made, or what a call to methods that return no null gave it (NonNullReturnFinder): the console's
// writers, composed from factories and a cached platform's streams. Such a parameter, and a managed address every caller
// passes that of a local, argument, static, array element or field, is recorded in CilMethodBody.NonNullArguments,
// whose accesses the null-check proofs then need not check: a `ref` or `out` parameter its callers pass a local's
// address dereferences it unchecked, so a loop reading it is not copied behind a test either.
internal sealed class ConstantArgumentProgramReducer(
    ICallArgumentConstantCollector arguments,
    INonNullReturnFinder returns,
    IMethodSpecializer rewrites,
    IReachableMethodAnalyzer analyzer,
    ICalledMethodResolver calls,
    IReachingStores argumentStores) : IReachableProgramReducer
{
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IReachingStores _argumentStores = argumentStores ?? throw new ArgumentNullException(nameof(argumentStores));
    private readonly ICallArgumentConstantCollector _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly INonNullReturnFinder _returns = returns ?? throw new ArgumentNullException(nameof(returns));
    private readonly IMethodSpecializer _rewrites = rewrites ?? throw new ArgumentNullException(nameof(rewrites));
    private readonly IReachableMethodAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));

    // More values than this are not worth tracking: a switch over them keeps most of its cases.
    internal const int MaximumValues = 64;

    private const string ObjectType = "primitive:object";

    // What each method this reducer specialized relied on its callers passing, by parameter (null where it relied on
    // nothing), across every specialization of it this compile: a later call passing another value is one none of them
    // saw, and the specialized body would read the wrong value (Verify).
    private readonly Dictionary<string, HashSet<ScalarConstant>?[]> _specialized = new(StringComparer.Ordinal);

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values).DistinctBy(body => body.Method.CanonicalName).ToArray();
        var boundaryKeys = roots.Methods.Concat(roots.InvokedMethods).Concat(program.Exports.Select(export => export.Method)).ToHashSet();
        if (program.EntryPoint is not null) boundaryKeys.Add(program.EntryPoint.Key);
        var sites = program.DispatchCallSites;
        // Sites of one slot use with one bound and one admitted set share their targets array (ReachableProgramBuilder):
        // each distinct declaration and array stands for all of them, so the targets below are read once per array, not
        // once per site.
        var distinctSites = sites.Values.DistinctBy(static site => (site.Declaration.CanonicalName, site.Targets, site.SharesObjectDispatch))
            .ToArray();
        // Each method's place in bodies, by name. Only a method in bodies has inputs, so what opens methods is kept as
        // places, each targets array's found once a reduction.
        var positions = new Dictionary<string, int>(bodies.Length, StringComparer.Ordinal);
        var boundary = new bool[bodies.Length];
        for (var position = 0; position < bodies.Length; position++)
        {
            positions.Add(bodies[position].Method.CanonicalName, position);
            // A known-argument copy shares its method's key, but only the direct calls that pass its values reach it.
            boundary[position] = bodies[position].Method.KnownArguments is null &&
                boundaryKeys.Contains(bodies[position].Method.Definition.Key);
        }
        var places = new MethodPlaces(positions);
        var targets = new TargetPlaces(places);
        OpenBoundaries(boundary, program, distinctSites, positions, targets);
        foreach (var body in bodies) OpenInlined(boundary, positions, body);
        var declarations = distinctSites.ToLookup(static site => site.Declaration.CanonicalName, StringComparer.Ordinal);
        var callees = new CalleeIndex(places, boundary, sites);
        // What a call to a method that returns no null passes on is a reference. The returns are read once a reduction,
        // from the bodies as they were: a rewrite keeps what a method returns.
        var nonNull = _returns.Find(bodies, sites);
        // A rewritten body's offsets may no longer be those its dispatch sites name.
        var rewrittenNonNull = nonNull.WithoutSites();
        // Collecting a body's calls reads only the body, so the bodies are collected on all cores.
        var calls = OrderedParallel.Map(bodies.Length, position => _arguments.Collect(bodies[position], nonNull));
        var callTargets = new int[]?[bodies.Length][];
        for (var position = 0; position < bodies.Length; position++) callTargets[position] = callees.Of(calls[position]);
        // The bodies and their calls as the reduction began, for the calls a rewrite removes (RemovedCalls).
        var started = (ManagedMethodBody[])bodies.Clone();
        var startCalls = (ImmutableArray<ConstantCallEvaluation>[])calls.Clone();
        var startTargets = (int[]?[][])callTargets.Clone();
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        while (true)
        {
            // A virtual call whose site is not listed may reach any target its declaration has anywhere, and a listed
            // site no read body makes (generated code, a caller the closure compiled other than from IL) passes its
            // targets what the reducer does not see.
            // Each declaration and each targets array is opened once, however many calls and sites name it.
            var open = (bool[])boundary.Clone();
            var read = new HashSet<string>(StringComparer.Ordinal);
            var unlisted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var evaluations in calls)
            {
                foreach (var call in evaluations)
                {
                    if (call.DispatchSite is not { } site) continue;
                    read.Add(site);
                    if (!sites.ContainsKey(site)) unlisted.Add(call.Method.CanonicalName);
                }
            }
            var opened = new HashSet<ImmutableArray<DispatchTargetModel>>();
            foreach (var declaration in unlisted)
            {
                foreach (var site in declarations[declaration])
                {
                    if (opened.Add(site.Targets)) Open(open, targets.Of(site.Targets));
                }
            }
            foreach (var (key, site) in sites)
            {
                if (!read.Contains(key) && opened.Add(site.Targets)) Open(open, targets.Of(site.Targets));
            }
            var inputs = Inputs(calls, callTargets, open);
            Verify(bodies, open, inputs, calls, callTargets);
            var changed = false;
            for (var position = 0; position < bodies.Length; position++)
            {
                var method = bodies[position];
                // The generic cycle cutoff's body of an instance only throws, and each round's closure makes it again.
                if (open[position] || method.Body.GenericRecursion is not null || inputs[position] is not { } known) continue;
                if (Specialize(method, known, out var relied) is not { } rewritten) continue;
                result[method.Method.CanonicalName] = rewritten;
                Record(method.Method.CanonicalName, relied);
                bodies[position] = _analyzer.Analyze(new ReachableMethodRequest(method.Method) { RewrittenBody = rewritten }).Body;
                OpenInlined(boundary, positions, bodies[position]);
                calls[position] = _arguments.Collect(bodies[position], rewrittenNonNull);
                callTargets[position] = callees.Of(calls[position]);
                (calls[position], callTargets[position]) = WithRemovedCalls(started[position], bodies[position],
                    startCalls[position], startTargets[position], calls[position], callTargets[position]);
                changed = true;
            }
            if (!changed) return result.ToImmutable();
        }
    }

    // A rewritten body's calls, with each call its body made when the reduction began to a method it no longer calls as
    // often. The chain takes a later optimization's change to a method only where no earlier one changed it
    // (ReachableProgramReductionChain), so it can take this reduction's specialization of a callee without its rewrite
    // of the caller: the caller's other body then still makes the call. A call the rewrite keeps passes the same values
    // in either body (the rewrite holds for what the callers pass), so its rewritten evaluation stands, and a value the
    // rewrite made known still specializes the callee in this reduction; a call it removed (folded to its result, or on
    // a branch the rewrite decided) is kept as it was, until a closure shows which body was taken. Calls carry no site,
    // so a removal is a target called fewer times; a body that copied in a method it did not before may call a target
    // again from the copy, so it keeps all its calls as they were.
    private static (ImmutableArray<ConstantCallEvaluation> Calls, int[]?[] Targets) WithRemovedCalls(
        ManagedMethodBody started, ManagedMethodBody rewritten, ImmutableArray<ConstantCallEvaluation> startCalls,
        int[]?[] startTargets, ImmutableArray<ConstantCallEvaluation> calls, int[]?[] targets)
    {
        if (!rewritten.Body.InlinedMethods.IsSubsetOf(started.Body.InlinedMethods))
        {
            return ([.. startCalls, .. calls], [.. startTargets, .. targets]);
        }
        var remaining = new Dictionary<int, int>();
        foreach (var places in startTargets)
        {
            foreach (var place in places ?? []) remaining[place] = remaining.GetValueOrDefault(place) + 1;
        }
        foreach (var places in targets)
        {
            foreach (var place in places ?? []) remaining[place] = remaining.GetValueOrDefault(place) - 1;
        }
        if (remaining.Values.All(static count => count <= 0)) return (calls, targets);
        var keptCalls = calls.ToBuilder();
        var keptTargets = new List<int[]?>(targets);
        for (var call = 0; call < startCalls.Length; call++)
        {
            // Only the targets that lost a call: the others' calls all remain, with their rewritten evaluations.
            if (startTargets[call] is not { } places ||
                places.Where(place => remaining[place] > 0).ToArray() is not { Length: > 0 } removed)
            {
                continue;
            }
            keptCalls.Add(startCalls[call]);
            keptTargets.Add(removed);
        }
        return (keptCalls.ToImmutable(), [.. keptTargets]);
    }

    // Opens the methods open in every pass besides the roots: those called other than from IL (from the host, native
    // callbacks, descriptors, generated callers), the targets of a site sharing the object dispatch body or declared on
    // object, and a target whose parameters are not its declaration's (a delegate's closed or open-instance target), which
    // does not take the site's arguments one for one.
    private static void OpenBoundaries(bool[] boundary, ReachableProgram program, DispatchCallSiteModel[] distinctSites,
        Dictionary<string, int> positions, TargetPlaces targets)
    {
        foreach (var name in program.CallableMethods.Keys.Concat(program.NativeCallbacks.Keys)
                     .Concat(program.MethodDescriptors.Values.Select(static method => method.CanonicalName))
                     .Concat(program.GeneratedCallees))
        {
            if (positions.TryGetValue(name, out var position)) boundary[position] = true;
        }
        foreach (var site in distinctSites)
        {
            if (site.SharesObjectDispatch || site.Declaration.DeclaringType.CanonicalName == ObjectType)
                Open(boundary, targets.Of(site.Targets));
        }
        // Reading every site's targets' signatures is most of this and reads only the program, so it runs on all cores.
        foreach (var places in OrderedParallel.Map(distinctSites.Length, index => Mismatched(distinctSites[index], positions)))
        {
            if (places is not null) Open(boundary, places);
        }
    }

    // The places of a site's targets whose parameter count is not its declaration's.
    private static int[]? Mismatched(DispatchCallSiteModel site, Dictionary<string, int> positions)
    {
        List<int>? found = null;
        var count = site.Declaration.Signature.ParameterTypes.Length;
        foreach (var target in site.Targets)
        {
            if (target.Method.Signature.ParameterTypes.Length != count &&
                positions.TryGetValue(target.Method.CanonicalName, out var position))
            {
                (found ??= []).Add(position);
            }
        }
        return found?.ToArray();
    }

    private static void Open(bool[] open, int[] places)
    {
        foreach (var place in places) open[place] = true;
    }

    // Opens the methods the body's optimizer inlined (CilMethodBody.InlinedMethods). Each copy stands where a call was,
    // passing what the body passed there, and no call is left for the reducer to read. A later round may optimize the
    // body again and leave the call, or inline a method whose IL makes it, and that call reaches the method's own body:
    // specialized on the calls the reducer did see, the body would be wrong for it. An interface method's body inlined
    // ImmutableQueue<int>.Enqueue, so the only call left passed Enqueue the 6 of ImmutableQueue.Create(6); Enqueue was
    // specialized to push 6, and once the caller inlined the interface method, the Enqueue(7) it then made pushed 6.
    private static void OpenInlined(bool[] open, Dictionary<string, int> positions, ManagedMethodBody body)
    {
        foreach (var name in body.Body.InlinedMethods)
        {
            if (positions.TryGetValue(name, out var position)) open[position] = true;
        }
    }

    // Records what a specialization relied on, keeping for each parameter only the values every specialization of the
    // method saw: each starts from the body the one before left.
    private void Record(string method, HashSet<ScalarConstant>?[] relied)
    {
        if (_specialized.TryGetValue(method, out var earlier))
        {
            for (var index = 0; index < relied.Length && index < earlier.Length; index++)
            {
                if (earlier[index] is not { } seen) continue;
                if (relied[index] is { } values) values.IntersectWith(seen);
                else relied[index] = [.. seen];
            }
        }
        _specialized[method] = relied;
    }

    // Fails the compile where a call passes a method this reducer specialized a constant that no specialization of it
    // saw: its body would read the wrong value, so the reducer missed a call when it specialized. A value not known
    // proves nothing (a rewritten caller's call can be read with less than it was before), nor does an open method's.
    private void Verify(ManagedMethodBody[] bodies, bool[] open, HashSet<ScalarConstant>?[]?[] inputs,
        ImmutableArray<ConstantCallEvaluation>[] calls, int[]?[][] callTargets)
    {
        if (_specialized.Count == 0) return;
        for (var position = 0; position < bodies.Length; position++)
        {
            if (open[position] || inputs[position] is not { } passed ||
                !_specialized.TryGetValue(bodies[position].Method.CanonicalName, out var relied))
            {
                continue;
            }
            for (var index = 0; index < relied.Length && index < passed.Length; index++)
            {
                if (relied[index] is not { } seen || passed[index] is not { } values) continue;
                foreach (var value in values)
                {
                    if (seen.Contains(value)) continue;
                    throw new InvalidOperationException(
                        $"The constant argument reducer specialized '{bodies[position].Method.CanonicalName}' on parameter " +
                        $"{index} being one of [{string.Join(", ", seen)}], and a call it did not see passes {value}: " +
                        Passers(bodies, calls, callTargets, position, index, value) + ".");
                }
            }
        }
    }

    // The bodies whose calls to the callee pass the value for the parameter, for the backstop's message: where the call
    // the specialization missed is. A body that passes on one of its own parameters there is followed to its callers,
    // a few levels up.
    private static string Passers(ManagedMethodBody[] bodies, ImmutableArray<ConstantCallEvaluation>[] calls,
        int[]?[][] callTargets, int callee, int index, ScalarConstant value, int depth = 0)
    {
        var passers = new List<string>();
        for (var position = 0; position < calls.Length; position++)
        {
            for (var call = 0; call < calls[position].Length; call++)
            {
                if (callTargets[position][call] is not { } callees || !callees.Contains(callee)) continue;
                var evaluation = calls[position][call];
                if (index >= evaluation.Arguments.Length) continue;
                if (Equals(evaluation.Arguments[index], value))
                {
                    passers.Add($"'{bodies[position].Method.CanonicalName}' passes it");
                }
                else if (!evaluation.ForwardedParameters.IsDefault && evaluation.ForwardedParameters[index] is var parameter && parameter >= 0)
                {
                    passers.Add($"'{bodies[position].Method.CanonicalName}' passes on its parameter {parameter}" + (depth < 3
                        ? " (" + Passers(bodies, calls, callTargets, position, parameter, value, depth + 1) + ")"
                        : ""));
                }
            }
        }
        return passers.Count == 0 ? "no body's call passes it" : string.Join("; ", passers.Distinct(StringComparer.Ordinal));
    }

    // The values each target's direct callers pass for each parameter: a set of constants, or null where a caller
    // passes anything else or a parameter of an open method (one called other than directly). A caller that passes on
    // its own parameter passes what that parameter holds, so the sets grow until none does. A method's calls that pass
    // on its parameters are taken up again only when one of its own parameters' sets grows: each set only grows, or
    // gives up once, so the work is bounded by the forwarding calls times the values a parameter can hold, not by the
    // program's size times the longest chain of forwarding calls. Each call reaches the callees reached[position] lists
    // for it, found when its body's calls were collected; an open callee's inputs are never read, so it is passed
    // nothing.
    private static HashSet<ScalarConstant>?[]?[] Inputs(ImmutableArray<ConstantCallEvaluation>[] calls,
        int[]?[][] reached, bool[] open)
    {
        var inputs = new HashSet<ScalarConstant>?[]?[calls.Length];
        var forwards = new List<Forward>?[calls.Length];
        for (var position = 0; position < calls.Length; position++)
        {
            var evaluations = calls[position];
            for (var index = 0; index < evaluations.Length; index++)
            {
                if (reached[position][index] is not { } callees) continue;
                foreach (var callee in callees)
                {
                    if (!open[callee]) Pass(position, evaluations[index], callee);
                }
            }
        }
        var callers = new HashSet<ScalarConstant>?[]?[calls.Length];
        var pending = new Queue<int>();
        var queued = new bool[calls.Length];
        for (var position = 0; position < calls.Length; position++)
        {
            callers[position] = open[position] ? null : inputs[position];
            if (forwards[position] is null) continue;
            pending.Enqueue(position);
            queued[position] = true;
        }
        while (pending.TryDequeue(out var position))
        {
            queued[position] = false;
            var caller = callers[position];
            foreach (var forward in forwards[position]!)
            {
                var known = forward.Known;
                if (known[forward.Index] is not { } values) continue;
                var grew = false;
                if (caller?[forward.Parameter] is not { } passed)
                {
                    known[forward.Index] = null;
                    grew = true;
                }
                else
                {
                    foreach (var constant in passed)
                    {
                        if (values.Contains(constant)) continue;
                        grew = true;
                        if (!Add(known, forward.Index, values, constant)) break;
                    }
                }
                // A callee that passes none of its parameters on has nothing to carry further.
                if (grew && forwards[forward.Callee] is not null && !queued[forward.Callee])
                {
                    queued[forward.Callee] = true;
                    pending.Enqueue(forward.Callee);
                }
            }
        }
        return inputs;

        // What one call passes one of its callees, whose inputs are made the first time a call reaches it, with one set
        // per argument.
        void Pass(int position, ConstantCallEvaluation call, int callee)
        {
            var known = inputs[callee];
            if (known is null)
            {
                inputs[callee] = known = new HashSet<ScalarConstant>?[call.Arguments.Length];
                for (var index = 0; index < known.Length; index++) known[index] = [];
            }
            if (known.Length != call.Arguments.Length) throw new InvalidOperationException("Incoming calls disagree on their target signature.");
            for (var index = 0; index < known.Length; index++)
            {
                if (call.Arguments[index] is { } constant && known[index] is { } values) Add(known, index, values, constant);
                else if (call.Arguments[index] is null && Forwarded(call, index) < 0) known[index] = null;
                if (Forwarded(call, index) is var parameter && parameter >= 0)
                    (forwards[position] ??= []).Add(new(parameter, known, index, callee));
            }
        }

        static int Forwarded(ConstantCallEvaluation call, int index) =>
            call.ForwardedParameters.IsDefault ? -1 : call.ForwardedParameters[index];

        // Adds the constant, or gives up on the parameter past MaximumValues; false once given up.
        static bool Add(HashSet<ScalarConstant>?[] known, int index, HashSet<ScalarConstant> values, ScalarConstant constant)
        {
            values.Add(constant);
            if (values.Count <= MaximumValues) return true;
            known[index] = null;
            return false;
        }
    }

    // A call's argument that passes on its caller's parameter: the parameter, the callee's values for the argument, and
    // the callee's place in bodies.
    private readonly record struct Forward(int Parameter, HashSet<ScalarConstant>?[] Known, int Index, int Callee);

    // The methods each call may pass its arguments to, by place in bodies: a direct call's method, or the targets of a
    // virtual call's listed site that take as many arguments, each once (a site not listed passes nothing). Methods open
    // in every pass are left out. Sites share their targets arrays (see Reduce), so an array's callees are found once a
    // reduction for each argument count, not once per call and pass: finding them per call and pass took most of the
    // reducer's time on the issue-253 three-app at O3.
    private sealed class CalleeIndex(
        MethodPlaces places,
        bool[] boundary,
        ImmutableDictionary<string, DispatchCallSiteModel> sites)
    {
        private readonly Dictionary<(ImmutableArray<DispatchTargetModel> Targets, int Count), int[]> _arrays = [];
        private readonly int[]?[] _direct = new int[]?[boundary.Length];

        internal int[]?[] Of(ImmutableArray<ConstantCallEvaluation> calls)
        {
            var reached = new int[]?[calls.Length];
            for (var index = 0; index < calls.Length; index++) reached[index] = Of(calls[index]);
            return reached;
        }

        private int[]? Of(ConstantCallEvaluation call)
        {
            if (call.DispatchSite is null)
            {
                var callee = places.Of(call.Method);
                return callee >= 0 && !boundary[callee] ? _direct[callee] ??= [callee] : null;
            }
            if (!sites.TryGetValue(call.DispatchSite, out var site)) return null;
            var key = (site.Targets, call.Arguments.Length);
            if (_arrays.TryGetValue(key, out var callees)) return callees;
            var found = new HashSet<int>();
            var ordered = new List<int>();
            foreach (var target in site.Targets)
            {
                if (target.Method.Signature.ParameterTypes.Length != call.Arguments.Length) continue;
                var callee = places.Of(target.Method);
                if (callee >= 0 && !boundary[callee] && found.Add(callee)) ordered.Add(callee);
            }
            _arrays.Add(key, callees = [.. ordered]);
            return callees;
        }
    }

    // Each method's place in bodies (-1 for none), by the method model: sites' targets arrays share their slot use's
    // targets, so one model is asked about many times, and its canonical name is hashed only the first time.
    private sealed class MethodPlaces(Dictionary<string, int> positions)
    {
        private readonly Dictionary<MethodInstanceModel, int> _places = new(ReferenceEqualityComparer.Instance);

        internal int Of(MethodInstanceModel method)
        {
            if (_places.TryGetValue(method, out var place)) return place;
            _places.Add(method, place = positions.TryGetValue(method.CanonicalName, out var position) ? position : -1);
            return place;
        }
    }

    // The places in bodies of a targets array's methods, found once a reduction for each array: sites share arrays (see
    // Reduce), and each pass opens the arrays of the sites no read body makes.
    private sealed class TargetPlaces(MethodPlaces methods)
    {
        private readonly Dictionary<ImmutableArray<DispatchTargetModel>, int[]> _places = [];

        internal int[] Of(ImmutableArray<DispatchTargetModel> targets)
        {
            if (_places.TryGetValue(targets, out var places)) return places;
            var found = new List<int>(targets.Length);
            foreach (var target in targets)
            {
                var position = methods.Of(target.Method);
                if (position >= 0) found.Add(position);
            }
            _places.Add(targets, places = [.. found]);
            return places;
        }
    }

    // The method with its constant parameters' loads replaced, its switches on parameters pruned and the result folded,
    // or null when nothing changes.
    private CilMethodBody? Specialize(ManagedMethodBody method, HashSet<ScalarConstant>?[] inputs,
        out HashSet<ScalarConstant>?[] relied)
    {
        // An instance method's argument 0 is its receiver; the collected constants are its declared parameters.
        var receiver = method.Method.Definition.IsStatic ? 0 : 1;
        var instructions = method.Body.Instructions;
        var values = (HashSet<ScalarConstant>?[])inputs.Clone();
        var stored = new HashSet<int>();
        for (var position = 0; position < instructions.Length; position++)
        {
            if (instructions[position] is not { Operation: CilOperation.LoadArgumentAddress or CilOperation.StoreArgument, Operand: CilOperand.Index index } ||
                (uint)(index.Value - receiver) >= (uint)values.Length) continue;
            if (instructions[position].Operation == CilOperation.StoreArgument) stored.Add(index.Value);
            else if (!CharSpanParameterReads.ReadsOnly(instructions, position, _calls)) values[index.Value - receiver] = null;
        }
        // What the rewrite may rely on: the loads no store reaches read a stored parameter's value too.
        relied = [.. values.Select(static set => set is null ? null : new HashSet<ScalarConstant>(set))];
        // A parameter the method stores to holds its callers' constant only until a store: the loads no store reaches
        // read it (`comparer ??= Comparer<T>.Default` tests the caller's value, then the stored one is read). Everything
        // else that reads the whole parameter (switches, null tests, span reads) leaves it alone.
        var entered = EnteredLoads(method, receiver, values, stored);
        foreach (var argument in stored) values[argument - receiver] = null;
        // A parameter every caller passes the same constant is that constant.
        var known = values.Select(static set => set is { Count: 1 } ? set.Single() : null).ToArray();
        var pruned = PrunedSwitches(instructions, receiver, values);
        var tested = NullTests(instructions, receiver, known);
        // Every argument no caller passes null is non-null to the null-check proofs, whether the method tests it or
        // dereferences it.
        var nonNull = method.Body.NonNullArguments.Union(Enumerable.Range(0, known.Length)
            .Where(index => known[index] is ScalarConstant.NonNull).Select(index => index + receiver));

        ImmutableArray<CilInstruction>.Builder? replaced = null;
        for (var position = 0; position < instructions.Length; position++)
        {
            var instruction = instructions[position];
            var replacement = Replacement(method, instruction, receiver, known) ??
                (entered.Loads.Contains(instruction.Offset) ? Replacement(method, instruction, receiver, entered.Known) : null) ??
                EmptySpanRead(instructions, position, receiver, known) ??
                pruned.GetValueOrDefault(position) ?? tested.GetValueOrDefault(position);
            if (replacement is null)
            {
                replaced?.Add(instruction);
                continue;
            }
            if (replaced is null)
            {
                replaced = ImmutableArray.CreateBuilder<CilInstruction>(instructions.Length);
                replaced.AddRange(instructions, position);
            }
            replaced.Add(replacement);
        }
        var rewritten = replaced is null ? instructions : replaced.MoveToImmutable();
        var lengths = EmptySpanLengthLoads(instructions, receiver, known);
        if (replaced is null && lengths.Count == 0 && nonNull.Count == method.Body.NonNullArguments.Count) return null;
        var body = method.Body with { Instructions = rewritten, NonNullArguments = nonNull };
        if (lengths.Count != 0)
        {
            // Each _length load of an empty span becomes its address's pop and the length, 0.
            var lists = rewritten.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
            foreach (var load in lengths)
            {
                lists[load] =
                [
                    rewritten[load] with { Operation = CilOperation.Pop, Operand = new CilOperand.None() },
                    new CilInstruction(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                ];
            }
            body = RenumberedInstructions.Splice(body, lists);
        }
        return _rewrites.Rewrite(body);
    }

    // The reader lowers a switch to a test per case (LoweredSwitchTests), after the load of the value it switches on. On
    // a parameter whose callers pass only some of the cases' values (one value included, which the fold's
    // ConstantSwitchRewriter would also take once the load is that constant), the test for any
    // other value never succeeds: its ldc.i4 becomes a pop and its bne.un a br to the next test, which leaves the stack as it
    // was, and the case only that test reached becomes unreachable. Where every value the callers pass has a test in the
    // chain, the last of those tests cannot fail, so its ldc.i4 becomes a pop and its bne.un a nop, and the default after
    // the chain (string.Compare's OrdinalIgnoreCase for a caller passing Ordinal) becomes unreachable too. A test that
    // anything but the one before it enters may see another value, so the chain stops there.
    private static Dictionary<int, CilInstruction> PrunedSwitches(
        ImmutableArray<CilInstruction> instructions, int receiver, HashSet<ScalarConstant>?[] values)
    {
        var pruned = new Dictionary<int, CilInstruction>();
        if (!values.Any(static set => set is { Count: > 0 })) return pruned;
        var entries = LoweredSwitchTests.Entries(instructions);
        for (var position = 0; position < instructions.Length; position++)
        {
            if (instructions[position] is not { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index index } ||
                (uint)(index.Value - receiver) >= (uint)values.Length ||
                values[index.Value - receiver] is not { Count: > 0 } set || !set.All(static value => value is ScalarConstant.Int32))
            {
                continue;
            }
            var covered = new HashSet<ScalarConstant>();
            var lastKept = -1;
            for (var test = position + 1;
                LoweredSwitchTests.IsTest(instructions, test, entries, first: test == position + 1);
                test += LoweredSwitchTests.Length)
            {
                var value = new ScalarConstant.Int32(LoweredSwitchTests.Value(instructions, test));
                if (set.Contains(value))
                {
                    covered.Add(value);
                    lastKept = test;
                    continue;
                }
                pruned[test + 1] = instructions[test + 1] with { Operation = CilOperation.Pop, Operand = new CilOperand.None() };
                pruned[test + 2] = instructions[test + 2] with { Operation = CilOperation.Branch };
            }
            if (lastKept >= 0 && covered.Count == set.Count)
            {
                pruned[lastKept + 1] = instructions[lastKept + 1] with { Operation = CilOperation.Pop, Operand = new CilOperand.None() };
                pruned[lastKept + 2] = instructions[lastKept + 2] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
            }
        }
        return pruned;
    }

    // The tests against null of a reference parameter every caller passes one that is not null, decided: `ldarg;
    // brtrue` (or brfalse) becomes a branch taken (or not), `ldarg; dup; brtrue` keeps the value it tests and branches,
    // as `p ?? fallback` and `p ?? throw` do, and `ldarg; ldnull; ceq` (or cgt.un) pushes the answer. A test that a
    // branch enters in the middle is left as it is.
    private static Dictionary<int, CilInstruction> NullTests(
        ImmutableArray<CilInstruction> instructions, int receiver, ScalarConstant?[] known)
    {
        var tested = new Dictionary<int, CilInstruction>();
        if (!known.Any(static constant => constant is ScalarConstant.NonNull)) return tested;
        var entered = instructions.Select(static instruction => instruction.Operand)
            .OfType<CilOperand.BranchTarget>().Select(static target => target.Offset).ToHashSet();
        for (var position = 0; position + 1 < instructions.Length; position++)
        {
            if (instructions[position] is not { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index index } ||
                (uint)(index.Value - receiver) >= (uint)known.Length || known[index.Value - receiver] is not ScalarConstant.NonNull ||
                entered.Contains(instructions[position + 1].Offset))
            {
                continue;
            }
            var next = instructions[position + 1];
            var after = position + 2 < instructions.Length && !entered.Contains(instructions[position + 2].Offset)
                ? instructions[position + 2]
                : null;
            switch (next.Operation)
            {
                case CilOperation.BranchIfTrue:
                    tested[position] = Nop(instructions[position]);
                    tested[position + 1] = next with { Operation = CilOperation.Branch };
                    break;
                case CilOperation.BranchIfFalse:
                    tested[position] = Nop(instructions[position]);
                    tested[position + 1] = Nop(next);
                    break;
                // C# tests a value it keeps (?? and ?.) only with brtrue.
                case CilOperation.Duplicate when after is { Operation: CilOperation.BranchIfTrue }:
                    tested[position + 1] = Nop(next);
                    tested[position + 2] = after with { Operation = CilOperation.Branch };
                    break;
                case CilOperation.LoadNull when after is { Operation: CilOperation.CompareEqual or CilOperation.CompareGreaterThanUnsigned }:
                    tested[position] = Nop(instructions[position]);
                    tested[position + 1] = Nop(next);
                    tested[position + 2] = after with
                    {
                        Operation = CilOperation.LoadInt32,
                        Operand = new CilOperand.ConstantI4(after.Operation == CilOperation.CompareEqual ? 0 : 1),
                    };
                    break;
            }
        }
        return tested;

        static CilInstruction Nop(CilInstruction instruction) =>
            instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
    }

    // A lowered case test at index at, entered only by falling into it (the first) or from the test before.
    // A span parameter every caller passes empty: ldarga becomes a nop and the Length or IsEmpty read after it its value.
    private CilInstruction? EmptySpanRead(ImmutableArray<CilInstruction> instructions, int position, int receiver, ScalarConstant?[] known)
    {
        var address = instructions[position].Operation == CilOperation.LoadArgumentAddress ? position : position - 1;
        if (address < 0 || instructions[address] is not { Operation: CilOperation.LoadArgumentAddress, Operand: CilOperand.Index index } ||
            (uint)(index.Value - receiver) >= (uint)known.Length || known[index.Value - receiver] is not ScalarConstant.EmptySpan ||
            CharSpanParameterReads.LengthProperty(instructions, address, _calls) is not { } read)
            return null;
        return address == position
            ? instructions[position] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() }
            : instructions[position] with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(read == "get_Length" ? 0 : 1) };
    }

    // The _length loads, by position, that read a span parameter every caller passes empty (the address straight from its
    // ldarga, or its scalarized copy's), where no branch enters between the ldarga and the load.
    private static List<int> EmptySpanLengthLoads(ImmutableArray<CilInstruction> instructions, int receiver, ScalarConstant?[] known)
    {
        var loads = new List<int>();
        if (!known.Any(static constant => constant is ScalarConstant.EmptySpan)) return loads;
        var targets = instructions.Select(static instruction => instruction.Operand)
            .OfType<CilOperand.BranchTarget>().Select(static target => target.Offset).ToHashSet();
        for (var position = 0; position < instructions.Length; position++)
        {
            if (instructions[position] is not { Operation: CilOperation.LoadArgumentAddress, Operand: CilOperand.Index index } ||
                (uint)(index.Value - receiver) >= (uint)known.Length || known[index.Value - receiver] is not ScalarConstant.EmptySpan ||
                CharSpanParameterReads.LengthLoad(instructions, position) is not { } load)
                continue;
            var entered = false;
            for (var between = position + 1; between <= load; between++) entered |= targets.Contains(instructions[between].Offset);
            if (!entered) loads.Add(load);
        }
        return loads;
    }

    // The loads of stored parameters that every caller passes one constant which read only that value, with the
    // constants; none when no such parameter is stored or the body is too large to follow its stores.
    private (HashSet<int> Loads, ScalarConstant?[] Known) EnteredLoads(
        ManagedMethodBody method, int receiver, HashSet<ScalarConstant>?[] values, HashSet<int> stored)
    {
        var known = new ScalarConstant?[values.Length];
        var slots = new HashSet<int>();
        foreach (var argument in stored)
        {
            if (values[argument - receiver] is not { Count: 1 } set) continue;
            known[argument - receiver] = set.Single();
            slots.Add(argument);
        }
        var loads = new HashSet<int>();
        if (slots.Count == 0 || _argumentStores.Resolve(method.ControlFlow.Graph, slots) is not { } reaching) return (loads, known);
        foreach (var (load, stores) in reaching)
        {
            if (stores is [ReachingStores.Entry]) loads.Add(load);
        }
        return (loads, known);
    }

    private static CilInstruction? Replacement(ManagedMethodBody method, CilInstruction instruction, int receiver, ScalarConstant?[] known)
    {
        if (instruction is not { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index index } ||
            (uint)(index.Value - receiver) >= (uint)known.Length || known[index.Value - receiver] is not { } constant) return null;
        var kind = method.Method.Signature.ParameterTypes[index.Value - receiver];
        if (constant is ScalarConstant.Int32 integer && kind == CliValueKind.I4)
        {
            return instruction with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(integer.Value) };
        }
        if (constant is ScalarConstant.Null && kind == CliValueKind.ManagedReference)
        {
            return instruction with { Operation = CilOperation.LoadNull, Operand = new CilOperand.None() };
        }
        return null;
    }
}
