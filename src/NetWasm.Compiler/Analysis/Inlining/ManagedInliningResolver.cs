// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;
using NetWasm.Compiler.Analysis.Inlining.ReceiverDereferences;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Inlining;

internal sealed class ManagedInliningResolver(
    ICalleeMethodBodyReader methodBodies,
    IMethodSpecializer specializer,
    ICalledMethodResolver calledMethods,
    IManagedInliningBodyValidator bodyValidator,
    ManagedMethodInliningPolicy policy,
    IMethodInitializationTriggerClassifier initializationTriggers,
    IRuntimeIntrinsicRegistry intrinsics,
    IJoinedLocalAddressesFactory joinedAddresses,
    IInlinedCopyCounter copies,
    ISelfTailCallFinder tailCalls,
    ICompilerHandledCallClassifier handledCalls,
    IInPlaceReceiverDecider inPlaceReceivers,
    ILocalAddressArgumentFinder localAddresses,
    IConstructorDereferenceDecider constructorDereferences,
    IReceiverCheckKeeper receiverChecks,
    int smallBodyInstructionLimit,
    int leafBodyInstructionLimit,
    int loopBodyInstructionLimit,
    int leafBodyILBytes = 0,
    IMembership<(string Caller, string Callee)>? programInlining = null,
    IProtectedCalleeClassifier? protectedCallees = null) : IManagedInliningResolver
{
    private readonly ICalleeMethodBodyReader _methodBodies = methodBodies ??
        throw new ArgumentNullException(nameof(methodBodies));
    private readonly IMethodSpecializer _specializer = specializer ??
        throw new ArgumentNullException(nameof(specializer));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));
    private readonly IManagedInliningBodyValidator _bodyValidator = bodyValidator ??
        throw new ArgumentNullException(nameof(bodyValidator));
    private readonly IMethodInitializationTriggerClassifier _initializationTriggers = initializationTriggers ??
        throw new ArgumentNullException(nameof(initializationTriggers));
    private readonly IProtectedCalleeClassifier _protectedCallees = protectedCallees ?? NoProtectedCallees.Instance;
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ??
        throw new ArgumentNullException(nameof(intrinsics));
    private readonly IInlinedCopyCounter _copies = copies ?? throw new ArgumentNullException(nameof(copies));
    private readonly ISelfTailCallFinder _tailCalls = tailCalls ?? throw new ArgumentNullException(nameof(tailCalls));
    private readonly IJoinedLocalAddressesFactory _joinedAddresses = joinedAddresses ??
        throw new ArgumentNullException(nameof(joinedAddresses));
    private readonly ICompilerHandledCallClassifier _handledCalls = handledCalls ??
        throw new ArgumentNullException(nameof(handledCalls));
    private readonly IInPlaceReceiverDecider _inPlaceReceivers = inPlaceReceivers ??
        throw new ArgumentNullException(nameof(inPlaceReceivers));
    private readonly ILocalAddressArgumentFinder _localAddresses = localAddresses ??
        throw new ArgumentNullException(nameof(localAddresses));
    private readonly IConstructorDereferenceDecider _constructorDereferences = constructorDereferences ??
        throw new ArgumentNullException(nameof(constructorDereferences));
    private readonly IReceiverCheckKeeper _receiverChecks = receiverChecks ??
        throw new ArgumentNullException(nameof(receiverChecks));
    private readonly ManagedMethodInliningPolicy _policy = policy switch
    {
        ManagedMethodInliningPolicy.Disabled or
        ManagedMethodInliningPolicy.Speed or
        ManagedMethodInliningPolicy.Loops => policy,
        _ => throw new ArgumentOutOfRangeException(nameof(policy)),
    };
    // How many copies of its own body a method's call of itself may stand in and still be inlined. The speed policy takes
    // two, so a small recursive method is inlined into itself twice, at each of its calls: two of three calls in a row
    // go, with their frames and argument moves. Methods that call each other in a cycle are inlined once round it, which
    // leaves one call for the whole cycle already. .NET's JIT takes no copy (IsDisallowedRecursiveInline); its calls cost
    // less than a Wasm engine's. The policies that weigh size take none.
    private readonly int _recursiveCopies = policy == ManagedMethodInliningPolicy.Speed ? 2 : 0;
    private readonly int _smallBodyInstructionLimit = smallBodyInstructionLimit >= 0
        ? smallBodyInstructionLimit
        : throw new ArgumentOutOfRangeException(nameof(smallBodyInstructionLimit));
    private readonly int _leafBodyInstructionLimit = leafBodyInstructionLimit >= 0
        ? leafBodyInstructionLimit
        : throw new ArgumentOutOfRangeException(nameof(leafBodyInstructionLimit));
    private readonly int _loopBodyInstructionLimit = loopBodyInstructionLimit >= 0
        ? loopBodyInstructionLimit
        : throw new ArgumentOutOfRangeException(nameof(loopBodyInstructionLimit));
    private readonly int _leafBodyILBytes = leafBodyILBytes >= 0
        ? leafBodyILBytes
        : throw new ArgumentOutOfRangeException(nameof(leafBodyILBytes));
    // Whether a callee qualifies depends only on the callee, so each is examined once.
    private readonly ConcurrentDictionary<string, Candidate?> _candidates = new(StringComparer.Ordinal);
    // The calls a whole-program reduction chose (FewCallSiteInliningProgramReducer), and the callees of those calls
    // examined as candidates whatever their shape.
    private readonly IMembership<(string Caller, string Callee)>? _programInlining = programInlining;
    private readonly ConcurrentDictionary<string, Candidate?> _chosenCandidates = new(StringComparer.Ordinal);
    // Whether a value type's instance method uses its receiver only in place, by callee.
    private readonly ConcurrentDictionary<string, bool> _receiversInPlace = new(StringComparer.Ordinal);

    // .NET's JIT always inlines a legal callee of up to 16 IL bytes, about
    // eight instructions. O3 trades size for speed, and sixteen measured faster
    // under Wasmtime than eight.
    internal const int SmallBodyInstructionLimit = 16;

    // The JIT's always-inline size (DEFAULT_ALWAYS_INLINE_SIZE): a callee of no more IL than this inlines at any call
    // site, since its body is about the size of the call it replaces. It holds where only loops otherwise inline, as at
    // Oz, for a callee that neither allocates nor throws: the JIT does not inline a throw helper either.
    internal const int AlwaysInlineILBytes = 16;

    // .NET's JIT also inlines larger callees when inlining pays. A straight-line
    // leaf called inside a loop pays: it makes no calls, so inlining it removes the
    // loop's call and lets the loop keep values in registers, and without branches
    // it leaves the loop in the shape bounds-check elimination recognizes. Outside
    // a loop the call runs once, and the extra code only raises the register
    // pressure of the rest of its caller. A tuple swap of two array elements is
    // seventeen instructions.
    internal const int LeafBodyInstructionLimit = 32;

    // A leaf is also within the 128 IL bytes .NET's JIT weighs a callee by at a loop's call site
    // (JitExtDefaultPolicyMaxIL): a pixel helper that packs four channels in 58 instructions is 112 bytes. It still
    // makes no calls and does not branch, so inlining it only removes the loop's call.
    internal const int LeafBodyILBytes = 128;

    // .NET's JIT weighs callees of up to 128 IL bytes and seven basic blocks
    // (JitExtDefaultPolicyMaxIL and JitExtDefaultPolicyMaxBB), and more at a
    // profiled hot call site. A call inside a loop is this compiler's hot call
    // site, so a callee there may also branch forward, within about 128 IL
    // bytes: fifty-six instructions at the 2.3 bytes per instruction of a
    // shading helper with a clamp. Its calls must be ones the next round
    // inlines, so the loop keeps no call of its own. A smaller branching callee
    // stays a call here: Binaryen inlines it after turning its branches into
    // selects, which kept a set-membership test branch-free that this inliner
    // left branching (sparse-set took 32% longer). It takes a function that
    // several calls reach only up to a size (flexible-inline-max-size, 20), and
    // an instruction here is about one of its nodes, so past that nobody else
    // inlines the callee: a test whether a character needs an escape, 21
    // instructions, was called for every character of a string.
    internal const int LoopBodyInstructionLimit = 56;
    internal const int LoopBodyBranchLimit = 6;

    // The speed policy takes a short loop that calls nothing anywhere, as one that counts a number's digits. Such loops
    // often go round only a few times, and a call costs more in WebAssembly than on a processor: an engine checks the stack
    // and saves and restores the registers the loop uses, about 25 instructions with Wasmtime. A loop that stores numbers of
    // four or eight bytes keeps its method: it may run as vectors there, and in its caller often doesn't.
    internal const int ShortLoopInstructionLimit = 32;
    internal const int LinkerInlinedInstructionLimit = 20;

    // A callee that takes an argument by reference keeps the caller's value in memory across the call, and inlining
    // it lets the caller keep that value in a register, so the priority tier takes one anywhere within the 100 bytes
    // of IL past which .NET's JIT does not inline a callee (DEFAULT_MAX_INLINE_SIZE): Dhrystone's Proc6, 62
    // instructions in 72 bytes that a constant argument mostly folds away, ran 1.8 times as long as a call under the
    // 56 instructions this budget used to count. A value type's instance method is such a callee, through its
    // instance: a JSON writer's methods for a byte and for a name each read and store two of its fields through that
    // address, and inlining them took 22% of the instructions off writing an order. Past the budget it takes one only where the call, outside the
    // caller's loops, passes the address of one of the caller's locals: an Adler-32 checksum's running sums then stay
    // in registers through its loop. Inside a loop it takes one only where the callee reads or writes a local of the
    // caller inside a loop of its own, through the parameter the call passes the local's address in: inlined, every
    // one of those accesses is a register access, or a struct's field one once the struct is split into locals. A root
    // finder called once per iteration with its two estimates by reference, which its own loop updates, ran 3.5 times
    // as long as a call, and a logic test whose loops update a work area struct's fields twice as long. Elsewhere the
    // callee reaches the local only once or twice, as a decoder's residual parser loads its left context before its
    // loop and stores it after, or the call passes an address the caller holds, or one into an array or a field, which
    // inlining keeps in memory all the same; inlining then only raises the register pressure of the whole caller. A
    // VP8 decoder ran 1.5 to 1.8 times as long with its macroblock routines inlined into the frame loop, and a VP8L
    // decoder 1.6 times as long with its pixel loop inlined into the method that reads its codes.
    // One that an inlined callee calls is taken too where it is as short as a loop's callee (LoopBodyInstructionLimit) and
    // allocates nothing: a JSON writer's `Open` was inlined and its write of one byte then stayed a call, twice for every
    // object, and taking such calls took 3 to 10% of the instructions off reading and writing one.
    internal const int ByReferenceBodyILBytes = 100;

    // A value type's instance method called inside a loop on the address of one of the caller's locals, as a foreach
    // calls a struct enumerator's MoveNext, keeps that local in memory for the whole loop while it stays a call: every
    // iteration stores the struct's fields through the address and loads them back. Inlined, the local is split into
    // plain locals. .NET's JIT weighs such a callee by the 128 IL bytes of a loop's call site
    // (JitExtDefaultPolicyMaxIL) and adds to its benefit for a value type's method (CALLEE_CLASS_VALUETYPE), so it
    // inlines List<T>.Enumerator's MoveNext, 117 bytes with its version check, which stayed a call here: a foreach over
    // a List<T> of 1,000 ints took 2.3 µs under V8, twenty times as long as over an array, and 0.42 µs inlined. Such a
    // callee inlines within those bytes when it branches only forward, within the loop body's branches, allocates
    // nothing, and leaves only as the loop-body tier allows or through a call that never returns: the throw helper of a
    // failed check, which stays a call on a cold path, as the JIT keeps one (see NonReturningCallRewriter). The loops
    // policy takes it only where that frees the local (see FreesTheLocal).
    internal const int ReceiverLoopBodyILBytes = 128;

    // A value type's instance method whose result is the condition of the caller's loop, called on the address of one of
    // the caller's locals, as a foreach calls MoveNext, may also loop itself, to skip what it does not yield: the hash
    // collections' enumerators step past free entries. The policies take such a callee within 192 IL bytes, which holds
    // HashSet<T>'s and Dictionary<TKey, TValue>'s key and value collections' MoveNext (135) and Dictionary<TKey,
    // TValue>'s (159) with room to spare, under the rules of ReceiverLoopBodyILBytes with backward branches allowed.
    // Inlined, the enumerator splits into locals and the call is gone. The JIT keeps such a MoveNext a call, but a call
    // costs it less: its frame holds the enumerator in registers around the call, where this compiler keeps it in
    // memory. Only a call that decides whether the loop goes round again counts, so a struct's method with a loop that a
    // loop merely calls stays a call, as does a MoveNext called outside a loop's condition.
    internal const int LoopConditionBodyILBytes = 192;

    // What the priority tier may compose into a wrapper that still counts as small under the speed policy (see IsSmall).
    internal const int ComposedBodyInstructionLimit = LoopBodyInstructionLimit;

    public ManagedInliningPlan? Resolve(ManagedInliningRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _policy == ManagedMethodInliningPolicy.Disabled ||
            request.Call.Operation is not (CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject) ||
            _calledMethods.Resolve(request.Call) is not { } method
            ? null
            : Resolve(request, method, forwarded: false);
    }

    // The plan for the call as a call to the method; a forwarder's call resolves once more, as a call to its callee.
    private ManagedInliningPlan? Resolve(ManagedInliningRequest request, MethodInstanceModel method, bool forwarded)
    {
        var copies = _copies.Count(request.Caller, request.Call, method);
        if (copies.OfCallee > (copies.CallsItself ? _recursiveCopies : 0) || !MayInline(request.Caller, request.Call, method))
        {
            return null;
        }

        // A call the program chose is taken outside the caller's loops whatever the callee's size, in whichever round
        // exposes it: it is one of the callee's few calls in the whole program, every one of which the reduction chose.
        // Only the speed policy runs that reduction (WholeProgramAnalyzerFactory), so no other policy sees a choice.
        // One the fusion planner chose is taken wherever it is, under every policy.
        var chosen = request.Planned || !request.InLoop &&
            _programInlining?.Contains((request.Caller.CanonicalName, method.CanonicalName)) == true;
        var candidate = _candidates.GetOrAdd(method.CanonicalName, _ => Examine(method)) ??
            (chosen ? _chosenCandidates.GetOrAdd(method.CanonicalName, _ => Examine(method, chosen: true)) : null);
        if (candidate is null)
        {
            return null;
        }
        // The speed policy takes a forwarder's call as the call to the callee it forwards to (see ForwardTarget).
        if (!forwarded && !chosen && _policy == ManagedMethodInliningPolicy.Speed && candidate.ForwardsTo is { } target)
        {
            return Resolve(request, target, forwarded: true);
        }
        // A recursion's copy takes the callee's code once more for one call less, so only a small body is worth it. One
        // that calls itself in tail position is to become a loop (SelfTailCallLooper), which takes one frame however deep
        // the recursion goes; a call left in a copy of it is no tail call any more.
        if (copies.OfCallee > 0 && (!candidate.Small || candidate.TailCallsItself))
        {
            return null;
        }
        // A wrapper that counts as small once the next round composes its priority callees into it does so only for a
        // call in the caller's own body (see IsSmall).
        var small = request.Nested ? candidate.Small : candidate.ComposesSmall;
        var loopBody = candidate.Leaf || candidate.LoopBody ||
            candidate.DelegateLoopBody && IsMadeForDelegateOf(request.Caller, method);
        // The priority shapes are unbounded in size, so calls exposed by an
        // earlier round take only small and explicitly aggressive callees, and
        // not allocating ones: a lazily initialized getter inlined through its
        // allocating initializer put that cold path into every caller. A callee
        // within the JIT's always-inline size passes too, as the JIT inlines one
        // at any depth, also when specialization made it more instructions than
        // a small callee: int.CompareTo's two ifs become two selects in 17, and
        // it stayed a call four calls below a sort's binary-search loop, through
        // the sort's span and comparer, taking the compared value's address at
        // every step. And so does one of the by-reference budget that a local's address goes to: ReadOnlySpan<T>.Slice,
        // called four calls down on a copy of a field, kept that copy in the caller's frame, which every call of the
        // caller then set up and cleared.
        if (request.SmallOnly && !chosen && !((small || KeepsALocalInMemory(request, candidate)) && !candidate.Allocates || candidate.Always) ||
            !request.Planned && !(_policy == ManagedMethodInliningPolicy.Loops
                // A field accessor inlines to the load the call's receiver
                // check already precedes, so it only shrinks its caller. So
                // does a small callee that receives an address, anywhere.
                ? candidate.Requested || candidate.Accessor || candidate.Always ||
                  small && candidate.ReceivesAnAddress && !(request.Nested && candidate.Allocates) ||
                  request.ReceiverCalls is { } receiverCalls && FreesTheLocal(request.Caller, receiverCalls) ||
                  request.InLoop && (small && !(request.Nested && candidate.Allocates) || loopBody)
                : chosen ||
                  small && !(request.Nested && candidate.Allocates) ||
                  loopBody && request.InLoop ||
                  candidate.ReceiverLoopBody && request.InLoop && request.LocalAddressArguments.Contains(0) ||
                  candidate.LoopCondition && request.InLoop && request.ConditionsLoop && request.LocalAddressArguments.Contains(0) ||
                  request.ReceiverCalls is { AnyInLoop: true } received && FreesTheLocal(request.Caller, received) ||
                  candidate.CallsInlineNextRound && request.InLoop && !request.Nested ||
                  candidate.ShortLoop && !request.SmallOnly ||
                  (request.Nested
                      // A by-reference callee passed a local's address keeps the local in memory for the
                      // whole method, however deep the round that exposed the call. A short method of a struct
                      // is mostly loads and stores of the fields a call of it passes the address of.
                      ? candidate.Requested || KeepsALocalInMemory(request, candidate) ||
                        candidate.ShortReceiverBody && !request.SmallOnly
                      : candidate.Priority ||
                        candidate.AnswersThroughAddress && !request.LocalAddressArguments.IsEmpty ||
                        candidate.TakesAnAddress &&
                        TakesPastTheBudget(request.LocalAddressArguments, request.InLoop, candidate.LoopLoadedParameters))))
        {
            return null;
        }
        // A callvirt checks its receiver for null before the callee runs. A callee that answers through an address may first
        // pass its instance on, and then makes the check in that call (ReceiverCheckKeeper).
        if (method.Definition.IsStatic || request.Call.Operation != CilOperation.CallVirtual || DereferencesReceiverFirst(candidate.Plan.Body))
        {
            return candidate.Plan;
        }
        return candidate.AnswersThroughAddress && _receiverChecks.Keep(candidate.Plan.Body) is { } keeping
            ? new(candidate.Plan.Method, keeping) { InstructionEntryStacks = candidate.Plan.InstructionEntryStacks, ILBytes = candidate.Plan.ILBytes }
            : null;
    }

    // Whether the call, left a call, keeps one of the caller's locals in memory that inlining it could free: a callee within
    // the by-reference budget that takes the local's address.
    private static bool KeepsALocalInMemory(ManagedInliningRequest request, Candidate candidate) =>
        candidate.TakesAnAddress && candidate.WithinByReferenceBudget &&
        TakesPastTheBudget(request.LocalAddressArguments, request.InLoop, candidate.LoopLoadedParameters);

    // A value type's instance method called on the address of one of the caller's locals keeps that local in memory,
    // so the caller enters a value frame on every call: `"&lt;".AsSpan().TryCopyTo(destination)` keeps the literal's
    // span there, and DefaultHtmlEncoder entered and left a frame for every char it escaped. Under the loops policy
    // such calls inline where that frees the local: the body takes its address only as the receiver of calls like
    // this one, and every one of them is a callee that does not allocate, within the leaf budget or, in a loop, within
    // the budgets a loop has for such a method (ReceiverLoopBodyILBytes and LoopConditionBodyILBytes), so the local
    // splits into plain locals once all are inlined: a foreach over a List<T> took 58 instructions an element with
    // MoveNext a call, and 17 inlined, in no more code. Where one stays a call, inlining the others keeps the local in
    // memory and only grows the caller. So does a callee that passes its receiver on, as BitVector256.Set passes its
    // array's address to an InlineArray accessor: inlined, the caller passes the local's address in its place.
    // A call outside the loop has the budget of a loop's call of the same callee: a method that calls MoveNext once ahead of
    // its loop, to start from the first element, kept the enumerator in memory for the whole loop, at 62 instructions an
    // element of a List<T> where 12 do. The speed policy takes such calls together where a loop makes one of them.
    private bool FreesTheLocal(MethodInstanceModel caller, LocalReceiverCalls calls)
    {
        if (calls.Inlinable is { } known) return known;
        var inLoops = calls.Calls.Where(static call => call.InLoop).Select(static call => call.Method.CanonicalName).ToHashSet();
        var conditions = calls.Calls.Where(static call => call.ConditionsLoop).Select(static call => call.Method.CanonicalName).ToHashSet();
        var frees = calls.Calls.All(received =>
            _copies.Count(caller, received.Call, received.Method).OfCallee == 0 && MayInline(caller, received.Call, received.Method) &&
            _candidates.GetOrAdd(received.Method.CanonicalName, _ => Examine(received.Method)) is { Allocates: false } candidate &&
            (candidate.Plan.Body.NonNopInstructionCount <= _leafBodyInstructionLimit ||
             candidate.ReceiverLoopBody && inLoops.Contains(received.Method.CanonicalName) ||
             candidate.LoopCondition && conditions.Contains(received.Method.CanonicalName)) &&
            _receiversInPlace.GetOrAdd(received.Method.CanonicalName,
                _ => _inPlaceReceivers.UsesReceiverInPlace(candidate.Plan.Body, candidate.Plan.InstructionEntryStacks)));
        calls.Inlinable = frees;
        return frees;
    }

    // Whether the method may be inlined at the call at all, whatever the policy. A method that needs the JavaScript host
    // the program lacks stays a call, so NW1023 names it at every level.
    private bool MayInline(MethodInstanceModel caller, CilInstruction call, MethodInstanceModel method) =>
        method.Definition.HasManagedBody &&
        !method.Definition.IsNoInlining &&
        !ReachabilityMarkers.ScansTypeTable(method) &&
        !method.Definition.RequiresJavaScriptHost &&
        !_handledCalls.Handles(method) &&
        !(_initializationTriggers.Classify(method.Definition) && !TriggeredByCaller(caller, method)) &&
        HasSupportedCallMetadata(call, method);

    // A call that triggers its type's initialization stays a call, except a static method of the caller's own type:
    // the caller runs only once that type's initialization was triggered, so the call's trigger finds it run or
    // running, as the JIT, which checks a class once, also finds it.
    private static bool TriggeredByCaller(MethodInstanceModel caller, MethodInstanceModel callee) =>
        callee.Definition.IsStatic && callee.DeclaringType.Equals(caller.DeclaringType) &&
        OwnTypeInitialization.InitializedOnEntry(caller.Definition, caller.DeclaringType.IsValueType);

    // Whether the caller is a known-argument copy made for a delegate of the method, as a sort's is for its comparison.
    // The copy is there for that call to be direct, and only the calls that pass this delegate reach it.
    private static bool IsMadeForDelegateOf(MethodInstanceModel caller, MethodInstanceModel method) =>
        caller.KnownArguments?.Arguments.Any(argument => argument.Value is KnownDelegateObject { Method: var target } &&
            target.CanonicalName == method.CanonicalName) == true;

    // A callee the program chose is a candidate whatever its shape; the others only in the shapes the policies take.
    private Candidate? Examine(MethodInstanceModel method, bool chosen = false)
    {
        if (!_methodBodies.TryReadMethodBody(method, out var read))
        {
            return null;
        }

        var body = _specializer.Rewrite(read) with
        {
            MethodInstance = method,
        };
        if (!IsSupportedBody(method, body))
        {
            return null;
        }
        var accessor = !method.Definition.IsStatic && IsReferenceFieldAccessor(body);
        // .NET's JIT expands the core library's intrinsics in place. One this compiler leaves as a managed body asks to
        // be inlined, as AggressiveInlining does, when that body is small once specialized; a larger body is a
        // software fallback, which the JIT calls.
        var requested = method.Definition.IsAggressiveInlining || method.Definition.IsIntrinsic && CountsAsSmall(body);
        // A value type's instance method receives its instance by address, as a by-reference static
        // method receives its argument, within the JIT's 100 bytes.
        var takesAnAddress = method.Definition.IsStatic
            ? TakesAnArgumentByReference(method)
            : method.DeclaringType.IsValueType && RemainingILBytes(read, body) <= ByReferenceBodyILBytes;
        // The speed policy takes both within those bytes anywhere (see ByReferenceBodyILBytes).
        var priority = requested || (method.Definition.IsStatic
            ? IsPriorityCandidate(method, body, RemainingILBytes(read, body))
            : accessor || takesAnAddress && _policy == ManagedMethodInliningPolicy.Speed);
        var withinByReferenceBudget = RemainingILBytes(read, body) <= ByReferenceBodyILBytes;
        var stacks = new Lazy<StackDictionary>(() => _bodyValidator.Validate(body));
        var small = IsSmall(body, _smallBodyInstructionLimit, stacks);
        var composesSmall = _policy == ManagedMethodInliningPolicy.Speed
            ? IsSmall(body, ComposedBodyInstructionLimit, stacks)
            : small;
        var ilBytes = RemainingILBytes(read, body);
        var leaf = IsLeaf(body, ilBytes);
        var loopBody = !leaf && IsLoopBody(body, LinkerInlinedInstructionLimit);
        var delegateLoopBody = !leaf && IsLoopBody(body, _smallBodyInstructionLimit);
        var allocates = Enumerable.Range(0, body.Instructions.Length).Any(index => Allocates(body, index));
        var always = !allocates && ilBytes <= AlwaysInlineILBytes &&
            !body.Instructions.Any(static instruction => instruction.Operation is CilOperation.Throw or CilOperation.Rethrow);
        var receiverLoopBody = !method.Definition.IsStatic &&
            method.DeclaringType.IsValueType && ilBytes <= ReceiverLoopBodyILBytes && IsReceiverLoopBody(body, loops: false);
        // A bool result (I4 on the stack) can be the caller's loop condition; whether it is depends on the call site
        // (ManagedInliningRequest.ConditionsLoop).
        var loopCondition = !method.Definition.IsStatic &&
            method.DeclaringType.IsValueType && method.Signature.ReturnType == CliValueKind.I4 &&
            ilBytes <= LoopConditionBodyILBytes && IsReceiverLoopBody(body, loops: true);
        var answersThroughAddress = !method.Definition.IsStatic && !method.DeclaringType.IsValueType && !allocates &&
            _policy == ManagedMethodInliningPolicy.Speed && TakesAnArgumentByReference(method) && withinByReferenceBudget;
        var forwardsTo = requested || _policy != ManagedMethodInliningPolicy.Speed ? null : ForwardTarget(method, body);
        var callsInlineNextRound = always && _policy == ManagedMethodInliningPolicy.Speed && CallsInlineNextRound(body);
        var shortLoop = _policy == ManagedMethodInliningPolicy.Speed && body.NonNopInstructionCount <= ShortLoopInstructionLimit &&
            body.Instructions.Any(static instruction => instruction.Operand is CilOperand.BranchTarget target && target.Offset <= instruction.Offset) &&
            !body.Instructions.Any(StoresAWideNumber) && IsReceiverLoopBody(body, loops: true);
        return chosen || priority || takesAnAddress || composesSmall || leaf || delegateLoopBody || forwardsTo is not null ||
            callsInlineNextRound || receiverLoopBody || loopCondition || answersThroughAddress || shortLoop
            ? new(new(method, body) { InstructionEntryStacks = stacks.Value, ILBytes = ilBytes }, requested, forwardsTo, priority,
                accessor, small, composesSmall, leaf, loopBody, allocates, always, callsInlineNextRound,
                TakesAnArgumentByReference(method) || !method.Definition.IsStatic && method.DeclaringType.IsValueType,
                takesAnAddress, takesAnAddress ? LoopLoadedParameters(body) : [])
            {
                WithinByReferenceBudget = withinByReferenceBudget,
                ReceiverLoopBody = receiverLoopBody,
                LoopCondition = loopCondition,
                ShortLoop = shortLoop,
                DelegateLoopBody = delegateLoopBody,
                AnswersThroughAddress = answersThroughAddress,
                TailCallsItself = !_tailCalls.Find(body).IsEmpty,
                ShortReceiverBody = !method.Definition.IsStatic && takesAnAddress && !allocates && _policy == ManagedMethodInliningPolicy.Speed &&
                    body.NonNopInstructionCount <= _loopBodyInstructionLimit,
            }
            : null;
    }

    // The parameters of a static method that its body loads inside one of its own loops, by index. A caller's local
    // passes its address only to a by-reference parameter, through which each such load reads or writes the local
    // once for every time the loop repeats.
    private static ImmutableHashSet<int> LoopLoadedParameters(CilMethodBody body)
    {
        var loops = LoopSpans.Of(body);
        return
        [
            .. body.Instructions
                .Where(instruction => instruction.Operation == CilOperation.LoadArgument &&
                    LoopSpans.Contain(loops, instruction.Offset))
                .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value),
        ];
    }

    // Small: the callee is small by itself, and calls no large priority callee (see IsSmall).
    // ComposesSmall: under the speed policy, the callee is small once the next round composes its large priority
    // callees into it; under the others, as Small.
    // Requested: the callee asks to be inlined, by AggressiveInlining or as a small intrinsic.
    // ForwardsTo: the callee asking to be inlined that this static callee only passes its arguments to, if any (see
    // ForwardTarget).
    // Always: the callee is within the JIT's always-inline size (ALWAYS_INLINE_SIZE, 16 IL bytes) and neither
    // allocates nor throws.
    // CallsInlineNextRound: under the speed policy, Always, and each call it makes is one the compiler replaces with
    // instructions or one the next round inlines (see CallsInlineNextRound).
    // ReceivesAnAddress: the callee takes an argument by reference, or is a value type's instance method, which
    // receives its instance by address. A call that passes the address of one of the caller's locals keeps that
    // local in memory for the whole method, and every read and write of it a load and a store; once the callee is
    // inlined, the local is a plain one. .NET's JIT adds three to the benefit multiplier of a value type's method
    // (CALLEE_CLASS_VALUETYPE), as it does for one that is mostly loads and stores.
    // TakesAnAddress: a static callee that takes an argument by reference, a priority candidate of any size where a
    // call outside the caller's loops passes it the address of one of the caller's locals, or a call inside them passes
    // one in one of its LoopLoadedParameters (see ByReferenceBodyILBytes).
    private sealed record Candidate(
        ManagedInliningPlan Plan, bool Requested, MethodInstanceModel? ForwardsTo, bool Priority, bool Accessor, bool Small, bool ComposesSmall, bool Leaf,
        bool LoopBody, bool Allocates, bool Always, bool CallsInlineNextRound, bool ReceivesAnAddress, bool TakesAnAddress,
        ImmutableHashSet<int> LoopLoadedParameters)
    {
        // Within the JIT's 100 bytes, so a later round may take it where a call passes a local's address.
        public bool WithinByReferenceBudget { get; init; }

        // A loop body, or one no larger than a leaf that is none, for it branches or makes a call: a loop takes such a
        // body only in a copy made for a delegate of it (see IsMadeForDelegateOf).
        public bool DelegateLoopBody { get; init; }

        // A value type's instance method that a loop takes where it calls it on a local's address (see
        // ReceiverLoopBodyILBytes).
        public bool ReceiverLoopBody { get; init; }

        // A value type's instance method that a loop takes where its result is the loop's condition and it is called on
        // a local's address, though it loops itself (see LoopConditionBodyILBytes).
        public bool LoopCondition { get; init; }

        // A method that is little more than a loop and calls nothing (see ShortLoopInstructionLimit).
        public bool ShortLoop { get; init; }

        // A class's instance method that takes an argument by reference within the JIT's 100 bytes, as a dictionary's
        // TryGetValue does: called with a local's address, it keeps that local in memory, as a static method does (see
        // ByReferenceBodyILBytes).
        public bool AnswersThroughAddress { get; init; }

        // A static method that calls itself in tail position.
        public bool TailCallsItself { get; init; }

        public bool ShortReceiverBody { get; init; }
    }

    // The IL bytes of a body as read whose code specialization left, as .NET's JIT measures a callee after ILLink has
    // removed the branches a feature switch decides: a branch a switch or constant decides leaves the code it cuts off
    // as nops, and that code does not count. Each instruction as read spans its IL bytes: in the decoder's numbering,
    // up to the next instruction, which also ends an instruction the decoder expanded; in a body renumbered since (a
    // switch's lowering, or a builder that laid the body out anew, as an async method's is), up to the next source
    // offset, the last a byte, while an instruction the builder made from no IL (an async method's dispatch and
    // suspensions, which .NET's JIT makes itself) spans nothing. Every instruction a rewrite makes from one keeps its
    // source offset, so that instruction counts once, and goes only when all of them are nops. A nop in the IL counts,
    // so a body nothing was removed from measures one past its furthest IL offset.
    private static int RemainingILBytes(CilMethodBody read, CilMethodBody body)
    {
        var spans = new Dictionary<int, int>();
        if (InDecodersNumbering(read.Instructions))
        {
            foreach (var instruction in read.Instructions)
            {
                spans[instruction.SourceOffset] = Math.Max(
                    spans.GetValueOrDefault(instruction.SourceOffset), instruction.NextOffset - instruction.SourceOffset);
            }
        }
        else
        {
            var starts = read.Instructions.Where(static instruction => instruction.OriginalOffset is not null)
                .Select(static instruction => instruction.SourceOffset).Distinct().Order().ToArray();
            for (var index = 0; index < starts.Length; index++)
            {
                spans[starts[index]] = index + 1 < starts.Length ? starts[index + 1] - starts[index] : 1;
            }
        }
        var remaining = body.Instructions
            .Where(static instruction => instruction.Operation != CilOperation.Nop)
            .Select(static instruction => instruction.SourceOffset)
            .Concat(read.Instructions
                .Where(static instruction => instruction.Operation == CilOperation.Nop)
                .Select(static instruction => instruction.SourceOffset))
            .ToHashSet();
        return spans.Where(span => remaining.Contains(span.Key)).Sum(static span => span.Value);
    }

    // Whether the instructions are numbered as the decoder numbers them, by IL offset: an instruction the decoder expanded
    // from one (it has an original offset) follows another from the same IL instruction, the first of which has none.
    // A body renumbered since numbers its instructions by place, and the first that has an original offset, at the
    // start or after one a builder made from no IL, does not follow one from its own IL instruction.
    private static bool InDecodersNumbering(ImmutableArray<CilInstruction> instructions)
    {
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].OriginalOffset is { } source &&
                (index == 0 || instructions[index - 1].SourceOffset != source))
            {
                return false;
            }
        }
        return true;
    }

    // A straight-line leaf makes no calls, not even to methods the compiler
    // replaces, since some of those allocate. It does not branch, allocate or
    // throw: without a branch a throw is unconditional, and inlining a throw
    // helper puts its cold path into every caller, as .NET's JIT avoids. It may
    // construct a value, as an operator returning a new struct does, when the
    // next round inlines the constructor: that only initializes storage.
    private bool IsLeaf(CilMethodBody body, int ilBytes) =>
        (body.NonNopInstructionCount <= _leafBodyInstructionLimit ||
            ilBytes <= _leafBodyILBytes) &&
        Enumerable.Range(0, body.Instructions.Length).All(index =>
            body.Instructions[index] is var instruction &&
            (instruction.Operation is not (
                CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject or CilOperation.Throw) ||
                instruction.Operation == CilOperation.NewObject && InlinedInTheNextRound(instruction)) &&
            !Allocates(body, index) &&
            instruction.Operand is not CilOperand.BranchTarget);

    // A loop body is larger than what the linker inlines, or than a small body, and may branch
    // forward but not loop, and neither allocates nor throws; each call it makes
    // is to an aggressive callee or to a small one that does not allocate, which
    // the next round inlines.
    private bool IsLoopBody(CilMethodBody body, int smallerLimit) =>
        body.NonNopInstructionCount is var size &&
        size > smallerLimit && size <= _loopBodyInstructionLimit &&
        body.Instructions.Count(static instruction => instruction.Operand is CilOperand.BranchTarget) <=
            LoopBodyBranchLimit &&
        Enumerable.Range(0, body.Instructions.Length).All(index =>
            body.Instructions[index] is var instruction &&
            instruction.Operation != CilOperation.Throw && !Allocates(body, index) &&
            (instruction.Operand is not CilOperand.BranchTarget target || target.Offset > instruction.Offset) &&
            (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject) ||
                InlinedInTheNextRound(instruction)));

    // The body of a value type's instance method that a loop takes where it calls the method on one of its locals (see
    // ReceiverLoopBodyILBytes): it branches only forward, or also back where it may loop (LoopConditionBodyILBytes),
    // within the loop body's branches, and allocates nothing; it throws only where a call that never returns precedes
    // the throw, and each other call is one the next round inlines.
    private bool IsReceiverLoopBody(CilMethodBody body, bool loops) =>
        body.Instructions.Count(static instruction => instruction.Operand is CilOperand.BranchTarget) <=
            LoopBodyBranchLimit &&
        Enumerable.Range(0, body.Instructions.Length).All(index =>
            body.Instructions[index] is var instruction &&
            !Allocates(body, index) &&
            (loops || instruction.Operand is not CilOperand.BranchTarget target || target.Offset > instruction.Offset) &&
            (instruction.Operation != CilOperation.Throw || instruction.Operand is CilOperand.NeverRuns) &&
            (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject) ||
                InlinedInTheNextRound(instruction) || NeverReturns(body, index)));

    private static bool NeverReturns(CilMethodBody body, int index) =>
        body.Instructions[index].Operation == CilOperation.Call && CallStops.After(body, index) is not null;

    // Under the speed policy a call inside a loop, in the caller's own body, takes a callee within the JIT's
    // always-inline size, as the size policies take one anywhere, when every call it makes is one the compiler replaces
    // with instructions or one the next round inlines, so inlined it leaves no call in the loop. A call an earlier
    // round exposed does not: the rounds after it take only small callees, so the wrapper's callee would stay a call. Such a wrapper is not small when its callee is a
    // large priority one (see IsSmall), and too short for the loop-body tier: Guid.Equals(Guid) =>
    // EqualsCore(this, g), kept a call, entered a value frame for g at every iteration of a loop comparing Guids and
    // ran three times as long as at Oz, which inlines it. One whose callee stays a call is left a call: inlined, it
    // would leave that call in the loop, and the value whose address it passes in the caller's memory.
    private bool CallsInlineNextRound(CilMethodBody body) =>
        body.Instructions.All(instruction =>
            instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject) ||
            _calledMethods.Resolve(instruction) is { } target && _intrinsics.TryGetIntrinsic(target.Definition.Key, out _) ||
            InlinedInTheNextRound(instruction));

    // A value type's constructor counts as such a call: newobj runs it on
    // storage the caller provides.
    private bool InlinedInTheNextRound(CilInstruction call) =>
        _calledMethods.Resolve(call) is { Definition: var definition } target &&
        definition is { HasManagedBody: true, IsNoInlining: false, RequiresJavaScriptHost: false } &&
        (call.Operation == CilOperation.Call ||
            call.Operation == CilOperation.NewObject && target.DeclaringType.IsValueType) &&
        !_intrinsics.TryGetIntrinsic(definition.Key, out _) &&
        (definition.IsAggressiveInlining ||
            _methodBodies.TryReadMethodBody(target, out var body) && CountsAsSmall(body) &&
            // A small intrinsic asks to be inlined, as an aggressive callee does.
            (definition.IsIntrinsic || !Enumerable.Range(0, body.Instructions.Length).Any(index => Allocates(body, index))));

    // The priority tier composes each large explicit priority callee into a
    // wrapper that calls it, so a wrapper is as large as its own instructions and
    // those callees' together, and is small while that stays within the limit.
    // Within the small limit, a wrapper of a large priority callee is never small.
    // Under the speed policy a call in the caller's own body takes a wrapper whose
    // whole stays within the loop-body tier's 56 instructions
    // (ComposedBodyInstructionLimit), since the next round composes its callees,
    // as the JIT, which judges a callee by its own IL, inlines a small argument
    // check that calls an aggressive comparison: ArgumentOutOfRangeException.
    // ThrowIfGreaterThanOrEqual<float> (12 instructions) calling float.CompareTo
    // (32) left Matrix4x4.CreatePerspective 1.4 times as slow as a call. Only an
    // aggressive callee composes: decimal.Round(decimal, int, MidpointRounding)
    // composed with its private by-reference overload was inlined into its
    // caller, where the overload, which asks for nothing, stayed a call. A call an
    // earlier round exposed does not: the rounds after the first take only what a
    // callee asks for, and the last ones only small callees, so the wrapper's
    // callees stay calls while its own code joins the inlined code around it.
    // A by-reference callee past the priority tier's budget stays a call in a
    // later round too, but under the speed policy the wrapper's own body takes
    // it where its call, outside the wrapper's loops, passes the address of one
    // of the wrapper's locals or arguments (see ByReferenceBodyILBytes), so such
    // a wrapper is not small either: inlined, it would leave in every caller a
    // call its own body composes, and the value whose address it passes in the
    // caller's memory. MemoryMarshal.TryGetArray (173 bytes of IL) called with
    // the address of its caller's out local stayed a call in a benchmark's
    // lambda, which then entered frames for the segment and for the callee:
    // 383 instructions a call, against 314 with the wrapper a call.
    // ValueStringBuilder.ToString (12 instructions around a 21-instruction
    // Span.Slice) inlined that way into a benchmark sink's formatting branch,
    // which never ran, and made every call of the sink 0.6 ns slower: the engine
    // saves the registers a function uses anywhere when it enters. The size
    // policies keep the small limit for the whole: composing there grew
    // Sdcb.SimdCodecs by 2% at Oz for no speed. A wrapper of a callee with no
    // body to read does not count as small. A small callee composes like any
    // other small callee in a later round, a by-reference callee past the tier's
    // budget stays a call, and a call that the compiler replaces with
    // instructions stays small.
    private bool IsSmall(
        CilMethodBody body,
        int limit,
        Lazy<StackDictionary> stacks)
    {
        if (!CountsAsSmall(body))
        {
            return false;
        }
        var composed = body.NonNopInstructionCount;
        StackSlotProducers? producers = null;
        IJoinedLocalAddresses? joined = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
                _calledMethods.Resolve(instruction) is not { } target ||
                !(target.Definition.IsAggressiveInlining || TakesAnArgumentByReference(target)) ||
                _intrinsics.TryGetIntrinsic(target.Definition.Key, out _))
            {
                continue;
            }
            if (!target.Definition.HasManagedBody || !_methodBodies.TryReadMethodBody(target, out var callee))
            {
                return false;
            }
            if (CountsAsSmall(callee))
            {
                continue;
            }
            // Under the speed policy, whose priority tier takes such a callee, the budget is weighed on the callee as
            // specialized, as the tier weighs it (see Examine); the other policies keep the body as read.
            var specialized = new Lazy<CilMethodBody>(() => _specializer.Rewrite(callee));
            if (!IsExplicitPriorityCandidate(target, RemainingILBytes(callee, callee)) &&
                !(_policy == ManagedMethodInliningPolicy.Speed &&
                    IsExplicitPriorityCandidate(target, RemainingILBytes(callee, specialized.Value))))
            {
                if (_policy == ManagedMethodInliningPolicy.Speed && target.Definition.IsStatic &&
                    TakesPastTheBudget(
                        _localAddresses.Find(producers ??= new(body, stacks.Value), index, target,
                            joined ??= _joinedAddresses.Create(body, stacks.Value)),
                        LoopSpans.Contain(LoopSpans.Of(body), instruction.Offset),
                        LoopLoadedParameters(specialized.Value)))
                {
                    return false;
                }
                continue;
            }
            // The next round takes only what a callee asks for, so a large by-reference callee that does not ask
            // stays a call there: inlined, the wrapper would leave it one in every caller instead of composing it
            // into its own body, and it is as large as that callee.
            if (!target.Definition.IsAggressiveInlining)
            {
                return false;
            }
            composed += callee.NonNopInstructionCount;
        }
        return composed <= limit;
    }

    private bool CountsAsSmall(CilMethodBody body) => body.NonNopInstructionCount <= _smallBodyInstructionLimit;

    // The callee a static method's body only passes its arguments to, in order and unchanged, when that callee asks to
    // be inlined and has the same signature: `=> Callee(arguments)`, as float.SinCos is to MathF.SinCos. A call to the
    // forwarder is then the call to its callee, so the speed policy resolves it as that call. Inlined as a body of its
    // own, the forwarder only exposed its callee's call to the next round, a round deeper, where Matrix4x4's rotations
    // reached MathF.SinCos past the depth at which nested rounds take only small callees; kept a call, it returned
    // its pair through a value frame its caller allocated.
    private MethodInstanceModel? ForwardTarget(MethodInstanceModel method, CilMethodBody body)
    {
        if (!method.Definition.IsStatic)
        {
            return null;
        }
        var operations = body.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        var parameters = method.Signature.ParameterSignatureTypes;
        if (operations.Length != parameters.Length + 2 ||
            operations[^1].Operation != CilOperation.Return ||
            operations[^2].Operation != CilOperation.Call ||
            Enumerable.Range(0, parameters.Length).Any(index =>
                operations[index] is not { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } ||
                argument != index) ||
            _calledMethods.Resolve(operations[^2]) is not { Definition: { IsStatic: true, HasManagedBody: true } } target ||
            !target.Signature.ReturnSignatureType.Equals(method.Signature.ReturnSignatureType) ||
            !target.Signature.ParameterSignatureTypes.SequenceEqual(parameters) ||
            _intrinsics.TryGetIntrinsic(target.Definition.Key, out _) ||
            !_methodBodies.TryReadMethodBody(target, out var callee))
        {
            return null;
        }
        return target.Definition.IsAggressiveInlining ||
            target.Definition.IsIntrinsic && CountsAsSmall(_specializer.Rewrite(callee))
            ? target
            : null;
    }

    private bool Allocates(CilMethodBody body, int index) => body.Instructions[index].Operation switch
    {
        // Constructing a value type initializes storage in place, and an
        // exception constructed for a throw is the cold path. A supported
        // body ends in a return, so an instruction follows.
        CilOperation.NewObject => _calledMethods.Resolve(body.Instructions[index]) is not { DeclaringType.IsValueType: true } &&
            body.Instructions[index + 1].Operation != CilOperation.Throw,
        CilOperation.NewArray or CilOperation.NewRectangularArray or CilOperation.Box => true,
        // Specialization turns a string's newobj into a call to its static Ctor, which still allocates the string:
        // read as a call, Span<char>.ToString counted as not allocating, so a nested round inlined it.
        CilOperation.Call => StringConstructorRewriter.IsConstructorCall(_calledMethods.Resolve(body.Instructions[index])),
        _ => false,
    };

    // Inlined code keeps the callvirt null check's order only when its first
    // effect, after pure pushes, dereferences the receiver.
    // The receiver faults first when the body's first effect reads or writes
    // one of its fields, makes a callvirt on it, which checks it, or calls a
    // method on it that does either first, as reading an auto-property does, or,
    // under the loops policy, passes it to a value type's constructor that does,
    // as a GetEnumerator does: a foreach's loop then needs no second copy for a
    // null collection. The speed policy keeps both copies: with one, an element
    // took 6 to 15% longer on an Apple M1, since Wasmtime makes the constants of a
    // loop again in each iteration, except in the second of two copies.
    private bool DereferencesReceiverFirst(CilMethodBody body, int depth = 0)
    {
        var operations = body.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        // A supported body ends in ret, so an effect always exists.
        var effect = Array.FindIndex(operations, static instruction =>
            instruction.Operation is not (CilOperation.LoadArgument or CilOperation.LoadInt32 or CilOperation.LoadNull));
        var instruction = operations[effect];
        // The body a call reaches can have a try, whose handlers would see the fault that the caller's check raises.
        if (body.ExceptionRegions.Any(region => region.Protects(instruction.Offset))) return false;
        return instruction.Operation switch
        {
            CilOperation.LoadField or CilOperation.LoadFieldAddress => IsReceiver(operations, effect - 1),
            CilOperation.StoreField => IsReceiver(operations, effect - 2),
            CilOperation.NewObject => _policy == ManagedMethodInliningPolicy.Loops && ConstructorDereferencesReceiver(operations, effect),
            CilOperation.Call or CilOperation.CallVirtual =>
                _calledMethods.Resolve(instruction) is
                { Definition: { IsStatic: false, JSImport: null, NativeImport: null, WitImport: null } definition } target &&
                !target.DeclaringType.IsValueType && !_intrinsics.TryGetIntrinsic(definition.Key, out _) &&
                IsReceiver(operations, effect - 1 - target.Signature.ParameterTypes.Length) &&
                (instruction.Operation == CilOperation.CallVirtual ||
                    depth < MaximumReceiverCallDepth && definition.HasBody &&
                    _methodBodies.TryReadMethodBody(target, out var targetBody) &&
                    DereferencesReceiverFirst(targetBody, depth + 1)),
            _ => false,
        };
    }

    // Whether the newobj, whose arguments are the pure pushes right before it, passes the receiver to a value type's
    // constructor that dereferences it before it does anything its caller could see. A constructor that triggers its
    // type's initialization runs that first.
    private bool ConstructorDereferencesReceiver(CilInstruction[] operations, int construction)
    {
        if (_calledMethods.Resolve(operations[construction]) is not { DeclaringType.IsValueType: true, Definition.HasManagedBody: true } constructor ||
            _handledCalls.Handles(constructor) || _initializationTriggers.Classify(constructor.Definition))
        {
            return false;
        }
        var count = constructor.Signature.ParameterTypes.Length;
        var received = Enumerable.Range(1, count)
            .Where(argument => IsReceiver(operations, construction - count - 1 + argument)).ToHashSet();
        return received.Count > 0 && _methodBodies.TryReadMethodBody(constructor, out var body) &&
            _constructorDereferences.DereferencesFirst(body, received);
    }

    private const int MaximumReceiverCallDepth = 2;

    private static bool IsReceiver(CilInstruction[] operations, int index) =>
        index >= 0 && operations[index] is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 0 } };

    private static bool HasSupportedCallMetadata(
        CilInstruction call,
        MethodInstanceModel method)
    {
        if (method.Definition.IsStatic)
        {
            return call.Operation == CilOperation.Call;
        }
        // Constructing a value type initializes a local; an object needs an allocation first.
        if (call.Operation == CilOperation.NewObject)
        {
            return method.DeclaringType.IsValueType;
        }

        // A value-type instance is passed by address to a direct call.
        return method.DeclaringType.IsValueType
            ? call.Operation == CilOperation.Call
            : call.Operation == CilOperation.Call ||
                !method.Definition.IsVirtual ||
                method.Definition.IsFinal;
    }

    private static bool IsPriorityCandidate(
        MethodInstanceModel method,
        CilMethodBody body,
        int ilBytes) =>
        IsExplicitPriorityCandidate(method, ilBytes) ||
        IsAggregateAddressForwardingWrapper(method, body);

    private static bool IsExplicitPriorityCandidate(MethodInstanceModel method, int ilBytes) =>
        method.Definition.IsAggressiveInlining ||
        TakesAnArgumentByReference(method) && ilBytes <= ByReferenceBodyILBytes;

    // Past its budget the priority tier takes a static by-reference callee only where the call, outside the caller's
    // loops, passes the address of one of the caller's locals or arguments, or, inside them, passes one in a parameter
    // the callee loads in a loop of its own (see ByReferenceBodyILBytes).
    // The elements the loop vectorizer takes (ElementwiseLoopVectorizer).
    private static bool StoresAWideNumber(CilInstruction instruction) =>
        instruction.Operation is CilOperation.StoreArrayElement or CilOperation.StoreObject && instruction.Operand is CilOperand.TypeIdentity { Value: var stored } &&
        ElementwiseCil.Lane(stored) != CliValueKind.Unknown;

    private static bool TakesPastTheBudget(
        ImmutableHashSet<int> localAddressArguments,
        bool inLoop,
        ImmutableHashSet<int> loopLoadedParameters) =>
        !localAddressArguments.IsEmpty && !inLoop || localAddressArguments.Overlaps(loopLoadedParameters);

    private static bool TakesAnArgumentByReference(MethodInstanceModel method) =>
        method.Signature.ParameterSignatureTypes.Any(
            static type => type.Shape == CliTypeShape.ManagedByReference);

    private static bool IsAggregateAddressForwardingWrapper(
        MethodInstanceModel method,
        CilMethodBody body)
    {
        var signature = method.Signature;
        if (signature.ReturnSignatureType.StackKind != CliValueKind.ValueType ||
            !body.LocalSignatureTypes.IsEmpty)
        {
            return false;
        }

        var operations = body.Instructions
            .Where(static instruction => instruction.Operation != CilOperation.Nop)
            .ToArray();
        if (operations.Length < 4 ||
            operations[^2] is not
            {
                Operation: CilOperation.LoadArgument,
                Operand: CilOperand.Index returnIndex,
            } ||
            !IsAggregateParameter(signature, returnIndex.Value) ||
            !signature.ParameterSignatureTypes[returnIndex.Value].Equals(
                signature.ReturnSignatureType))
        {
            return false;
        }

        var hasAddressProjection = false;
        var hasCall = false;
        foreach (var instruction in operations[..^2])
        {
            switch (instruction)
            {
                case
                {
                    Operation: CilOperation.LoadArgumentAddress,
                    Operand: CilOperand.Index index,
                } when IsAggregateParameter(signature, index.Value):
                    hasAddressProjection = true;
                    break;
                case { Operation: CilOperation.LoadInt32 }:
                    break;
                case { Operation: CilOperation.Call }:
                    hasCall = true;
                    break;
                default:
                    return false;
            }
        }

        return hasAddressProjection && hasCall;
    }

    private static bool IsAggregateParameter(
        MethodSignatureModel signature,
        int index) =>
        (uint)index < (uint)signature.ParameterSignatureTypes.Length &&
        signature.ParameterSignatureTypes[index].StackKind == CliValueKind.ValueType;

    private bool IsSupportedBody(
        MethodInstanceModel method,
        CilMethodBody body)
    {
        if (body.Method.Key != method.Definition.Key ||
            !body.ExceptionRegions.IsEmpty && !_protectedCallees.Supports(method, body) ||
            body.Instructions.IsEmpty ||
            body.Instructions[^1].Operation != CilOperation.Return ||
            body.LocalSignatureTypes.Length != body.Locals.Length ||
            // A constructed method's body is decoded in its own generic
            // context, so it moves into another method only when closed.
            body.LocalSignatureTypes.Any(static type => type.ContainsGenericParameters) ||
            body.Instructions.Any(static instruction => IsOpen(instruction.Operand)))
        {
            return false;
        }

        var offsets = body.Instructions
            .Select(static instruction => instruction.Offset)
            .ToHashSet();
        return body.Instructions.All(instruction =>
            // A throw leaves the inlined body the way it leaves a call.
            instruction.Operation is not (CilOperation.EndFilter or CilOperation.LocalAllocate) &&
            // These belong to an exception region.
            (!body.ExceptionRegions.IsEmpty ||
                instruction.Operation is not (CilOperation.Rethrow or CilOperation.Leave or CilOperation.EndFinally)) &&
            HasValidTargets(instruction.Operand, offsets));
    }

    private static bool IsOpen(CilOperand operand) => operand switch
    {
        CilOperand.TypeIdentity type => type.Value.ContainsGenericParameters,
        CilOperand.ExactType type => type.Value.ContainsGenericParameters,
        CilOperand.MethodInstance method => method.Value.DeclaringType.ContainsGenericParameters ||
            method.Value.MethodArguments.Any(static type => type.ContainsGenericParameters),
        CilOperand.FieldInstance field => field.Value.DeclaringType.ContainsGenericParameters ||
            field.Value.FieldType.ContainsGenericParameters,
        _ => false,
    };

    private static bool HasValidTargets(
        CilOperand operand,
        HashSet<int> offsets) => operand switch
        {
            CilOperand.BranchTarget target => offsets.Contains(target.Offset),
            _ => true,
        };

    private static bool IsReferenceFieldAccessor(CilMethodBody body)
    {
        var operations = body.Instructions
            .Where(static instruction => instruction.Operation != CilOperation.Nop)
            .ToArray();
        return operations is
        [
        {
            Operation: CilOperation.LoadArgument,
            Operand: CilOperand.Index { Value: 0 },
        },
        { Operation: CilOperation.LoadField or CilOperation.LoadFieldAddress },
        { Operation: CilOperation.Return },
        ];
    }
}
