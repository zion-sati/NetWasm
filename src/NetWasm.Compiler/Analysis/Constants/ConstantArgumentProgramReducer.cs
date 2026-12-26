// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.Analysis.Contradictions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Replaces a parameter every caller passes the same constant with that constant. A virtual call's callers are its
// dispatch sites' (each passes its arguments to every target the site lists); a site sharing the object dispatch body,
// a call on object's own methods, a constrained call left unresolved or a site the program no longer lists leaves its
// targets open, as do methods called other than from IL (exports, callbacks, descriptors, generated callers). A span
// parameter every caller passes at one length answers its Length and IsEmpty reads: a number type's TryFormat that an
// object hole calls with no format then keeps only its default format, not every format's parser. Where the direct callers pass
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
    ICallReachResolver reaches,
    IOpenMethodFinder boundaries,
    IUnseenSiteOpener unseen,
    IParameterInputSolver solver,
    IBrokenRelianceFinder broken,
    IUnsettledRelianceFinder unsettled,
    IProgramContradictionRecorder contradictions,
    IConstantRelianceRecorder recorder,
    IConstantArgumentSpecializer specializer,
    IRewrittenCallReader rewrittenCalls) : IReachableProgramReducer
{
    private readonly ICallArgumentConstantCollector _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly INonNullReturnFinder _returns = returns ?? throw new ArgumentNullException(nameof(returns));
    private readonly ICallReachResolver _reaches = reaches ?? throw new ArgumentNullException(nameof(reaches));
    private readonly IOpenMethodFinder _boundaries = boundaries ?? throw new ArgumentNullException(nameof(boundaries));
    private readonly IUnseenSiteOpener _unseen = unseen ?? throw new ArgumentNullException(nameof(unseen));
    private readonly IParameterInputSolver _solver = solver ?? throw new ArgumentNullException(nameof(solver));
    private readonly IBrokenRelianceFinder _broken = broken ?? throw new ArgumentNullException(nameof(broken));
    private readonly IUnsettledRelianceFinder _unsettled = unsettled ?? throw new ArgumentNullException(nameof(unsettled));
    private readonly IProgramContradictionRecorder _contradictions =
        contradictions ?? throw new ArgumentNullException(nameof(contradictions));
    private readonly IConstantRelianceRecorder _recorder = recorder ?? throw new ArgumentNullException(nameof(recorder));
    private readonly IConstantArgumentSpecializer _specializer = specializer ?? throw new ArgumentNullException(nameof(specializer));
    private readonly IRewrittenCallReader _rewrittenCalls = rewrittenCalls ?? throw new ArgumentNullException(nameof(rewrittenCalls));

    // What each method this reducer specialized relied on its callers passing, by parameter (null where it relied on
    // nothing), across every specialization of it this compile: a later call passing another value is one none of them
    // saw, and the specialized body would read the wrong value (IBrokenRelianceFinder).
    private readonly Dictionary<string, HashSet<ScalarConstant>?[]> _relied = new(StringComparer.Ordinal);

    // What was found broken, until a reduction's program shows that it holds.
    private ImmutableArray<BrokenReliance> _brokenEarlier = [];

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values).DistinctBy(body => body.Method.CanonicalName).ToArray();
        var sites = program.DispatchCallSites;
        // Sites of one slot use with one bound and one admitted set share their targets array (ReachableProgramBuilder):
        // each distinct declaration and array stands for all of them, so the targets below are read once per array, not
        // once per site.
        var distinctSites = sites.Values.DistinctBy(static site => (site.Declaration.CanonicalName, site.Targets, site.SharesObjectDispatch))
            .ToArray();
        // Each method's place in bodies, by name. Only a method in bodies has inputs, so what opens methods is kept as
        // places.
        var positions = new Dictionary<string, int>(bodies.Length, StringComparer.Ordinal);
        for (var position = 0; position < bodies.Length; position++) positions.Add(bodies[position].Method.CanonicalName, position);
        var places = new MethodPlaces(positions);
        var boundary = _boundaries.Find(program, roots, bodies, distinctSites, places);
        var declarations = distinctSites.ToLookup(static site => site.Declaration.CanonicalName, StringComparer.Ordinal);
        var reach = new CallReach(places, boundary, sites);
        // What a call to a method that returns no null passes on is a reference. The returns are read once a reduction,
        // from the bodies as they were: a rewrite keeps what a method returns.
        var nonNull = _returns.Find(bodies, sites);
        // A rewritten body's offsets may no longer be those its dispatch sites name.
        var rewrittenNonNull = nonNull.WithoutSites();
        // Collecting a body's calls reads only the body, so the bodies are collected on all cores.
        var calls = OrderedParallel.Map(bodies.Length, position => _arguments.Collect(bodies[position], nonNull));
        var callTargets = new int[]?[bodies.Length][];
        for (var position = 0; position < bodies.Length; position++) callTargets[position] = _reaches.Resolve(reach, calls[position]);
        // The bodies and their calls as the reduction began, for the calls a rewrite removes.
        var started = new MethodCalls[bodies.Length];
        for (var position = 0; position < bodies.Length; position++) started[position] = new(bodies[position], calls[position], callTargets[position]);
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        while (true)
        {
            var open = _unseen.Open(boundary, calls, sites, declarations, places);
            var inputs = _solver.Solve(calls, callTargets, open);
            var broken = _broken.Find(_relied, bodies, open, inputs, calls, callTargets);
            if (result.Count == 0)
            {
                broken = broken.AddRange(_unsettled.Find(_brokenEarlier, _relied, bodies, open, inputs, calls, callTargets));
                foreach (var reliance in broken) _contradictions.Record(reliance.Text);
            }
            // What this reduction specialized relied on the calls as they were then: the next round's program tells whether the
            // call is still in it.
            _brokenEarlier = broken;
            if (!broken.IsEmpty) return result.ToImmutable();
            var changed = false;
            for (var position = 0; position < bodies.Length; position++)
            {
                var method = bodies[position];
                // The generic cycle cutoff's body of an instance only throws, and each round's closure makes it again.
                if (open[position] || method.Body.GenericRecursion is not null || inputs[position] is not { } known) continue;
                if (_specializer.Specialize(method, known) is not { } specialization) continue;
                result[method.Method.CanonicalName] = specialization.Body;
                _recorder.Record(_relied, method.Method.CanonicalName, specialization.Relied);
                var read = _rewrittenCalls.Read(started[position], specialization.Body, reach, rewrittenNonNull);
                (bodies[position], calls[position], callTargets[position]) = (read.Body, read.Calls, read.Targets);
                changed = true;
            }
            if (!changed) return result.ToImmutable();
        }
    }
}
