// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class ManagedBodyBatchEmitter(
    ManagedLayoutForks forks,
    ManagedBodyWorker[] workers) : IManagedBodyBatchEmitter
{
    // Bodies are emitted a window at a time and each window is consumed while the next is emitted, so what a body
    // carries only until it is consumed (with compiled units on, the queries its emission made, their keys and
    // answers) is held for two windows rather than the whole set. On the three-app repro (Debug) the whole set's
    // queries were about 4 GB of emission's 12 GB heap peak; with windows nwc peaked at 14.1 GiB, not 17.0.
    internal const int Window = 4096;

    public void Emit(
        ImmutableArray<ManagedDefinitionEmission> ordered,
        IReadOnlyDictionary<EntityKey, StructuredMethod> methods,
        IReadOnlyDictionary<EntityKey, MethodRootMap> rootMaps,
        InstructionModuleTarget target,
        IFunctionIndexResolver indices,
        Action<int, ManagedBodyEmission> consume,
        Action<int, IReadOnlyList<ManagedBodyEmission>>? prepare = null) => Run(ordered.Length, consume, prepare, (worker, index) =>
    {
        var method = ordered[index];
        var restored = worker.Restorer?.Restore(method.Identity.CanonicalName,
            method.MethodKey.ToString(), methods[method.MethodKey], rootMaps[method.MethodKey], target);
        if (restored is not null && !worker.VerifiesUnits) return restored;
        var functions = new List<WasmFunctionDefinition>(1);
        var environments = new Dictionary<string, FilterEnvironmentLayout>(
            1, StringComparer.Ordinal);
        var emissions = new List<ManagedMethodEmissionRecord>(1);
        var log = Begin(worker);
        worker.Ordinary.Append(functions, environments, emissions,
            method.Identity, method.MethodKey, methods[method.MethodKey],
            rootMaps[method.MethodKey], View(target, log), Indices(indices, log));
        var environment = environments.Single();
        var emitted = End(log, new(functions.Single(), environment.Key, environment.Value, emissions.Single()));
        Replayed(worker, index, method.Identity.CanonicalName, emitted, (replay, unitReplay, functions, environments, emissions) =>
            replay.Ordinary.Append(functions, environments, emissions, method.Identity, method.MethodKey,
                methods[method.MethodKey], rootMaps[method.MethodKey], unitReplay.Target, unitReplay.Indices));
        return Verified(method.Identity.CanonicalName, restored, emitted);
    });

    public void Emit(
        ImmutableArray<ManagedMethodIdentity> ordered,
        IReadOnlyDictionary<string, MethodInstanceModel> instances,
        IReadOnlyDictionary<string, StructuredMethod> methods,
        IReadOnlyDictionary<string, MethodRootMap> rootMaps,
        InstructionModuleTarget target,
        IFunctionIndexResolver indices,
        Action<int, ManagedBodyEmission> consume,
        Action<int, IReadOnlyList<ManagedBodyEmission>>? prepare = null) => Run(ordered.Length, consume, prepare, (worker, index) =>
    {
        var identity = ordered[index];
        var key = identity.CanonicalName;
        var restored = worker.Restorer?.Restore(key, key, methods[key], rootMaps[key], target);
        if (restored is not null && !worker.VerifiesUnits) return restored;
        var functions = new List<WasmFunctionDefinition>(1);
        var environments = new Dictionary<string, FilterEnvironmentLayout>(
            1, StringComparer.Ordinal);
        var emissions = new List<ManagedMethodEmissionRecord>(1);
        var log = Begin(worker);
        worker.Constructed.Append(functions, environments, emissions,
            identity, instances[key], methods[key], rootMaps[key],
            View(target, log), Indices(indices, log));
        var environment = environments.Single();
        var emitted = End(log, new(functions.Single(), environment.Key, environment.Value, emissions.Single()));
        Replayed(worker, index, key, emitted, (replay, unitReplay, functions, environments, emissions) =>
            replay.Constructed.Append(functions, environments, emissions, identity, instances[key], methods[key],
                rootMaps[key], unitReplay.Target, unitReplay.Indices));
        return Verified(key, restored, emitted);
    });

    private delegate void ReplayAppend(ManagedBodyWorker replay, UnitReplay unitReplay,
        List<WasmFunctionDefinition> functions, Dictionary<string, FilterEnvironmentLayout> environments,
        List<ManagedMethodEmissionRecord> emissions);

    // Under verification with the early cutoff applying, a method emitted against the last
    // compile's answers must get the body emission gave it; a query the answers do not hold
    // only means the method cannot be replayed.
    private static void Replayed(ManagedBodyWorker worker, int index, string identity, ManagedBodyEmission emitted,
        ReplayAppend append)
    {
        if (worker.Replay is not { Worker: var replay, Units: var unitReplay }) return;
        var functions = new List<WasmFunctionDefinition>(1);
        var environments = new Dictionary<string, FilterEnvironmentLayout>(1, StringComparer.Ordinal);
        var emissions = new List<ManagedMethodEmissionRecord>(1);
        replay.Logger.BeginMethod(index);
        try
        {
            append(replay, unitReplay, functions, environments, emissions);
        }
        catch (UnitReplayMissException miss)
        {
            unitReplay.Missed(miss);
            return;
        }
        finally
        {
            replay.Logger.EndMethod();
        }
        RequireReplayedBody(identity, functions.Single().Body, emitted.Function.Body);
        unitReplay.Replayed();
    }

    // A replayed body must be the one emission wrote.
    internal static void RequireReplayedBody(string identity, byte[] replayed, byte[] emitted)
    {
        if (replayed.AsSpan().SequenceEqual(emitted)) return;
        var at = replayed.AsSpan().CommonPrefixLength(emitted);
        throw new InvalidOperationException(
            $"Replaying {identity} against the last compile gave a body that differs from emission at byte {at}.");
    }

    // A restored body must be the one emission writes; under verification both are made
    // and any difference fails the compile.
    internal static ManagedBodyEmission Verified(string identity, ManagedBodyEmission? restored,
        ManagedBodyEmission emitted)
    {
        if (restored is null)
            return emitted;
        var difference =
            restored.Function.Name != emitted.Function.Name ? "name" :
            !restored.Function.Type.SameAs(emitted.Function.Type) ||
                restored.Function.Type.Result != emitted.Function.Type.Result ? "type" :
            !restored.Function.Body.AsSpan().SequenceEqual(emitted.Function.Body) ? "body" :
            restored.Function.IsAggressiveInlining != emitted.Function.IsAggressiveInlining ||
                restored.Function.IsNoInlining != emitted.Function.IsNoInlining ? "inlining" :
            !restored.Function.CallSites.AsSpan().SequenceEqual(emitted.Function.CallSites.AsSpan()) ? "call sites" :
            restored.EnvironmentKey != emitted.EnvironmentKey ? "environment key" :
            restored.Record.Emission.WasmInstructionCount != emitted.Record.Emission.WasmInstructionCount
                ? "instruction count" :
            !restored.Record.Emission.OriginalBlockEmissionCounts.OrderBy(pair => pair.Key)
                .SequenceEqual(emitted.Record.Emission.OriginalBlockEmissionCounts.OrderBy(pair => pair.Key))
                ? "block counts" :
            null;
        if (difference is null)
            return restored;
        var at = restored.Function.Body.AsSpan().CommonPrefixLength(emitted.Function.Body);
        static string Window(byte[] body, int at) =>
            Convert.ToHexString(body.AsSpan(Math.Max(0, at - 8), Math.Min(24, body.Length - Math.Max(0, at - 8))));
        throw new InvalidOperationException(
            $"The compiled unit of {identity} restored a {difference} that differs from emission" +
            (difference == "body"
                ? $" at byte {at}: restored {Window(restored.Function.Body, at)}, emitted {Window(emitted.Function.Body, at)}."
                : "."));
    }

    // With compiled units on, a method is emitted against a view of the target that
    // records what it looks up, and its emission carries those queries.
    private static UnitDependencyLog? Begin(ManagedBodyWorker worker)
    {
        worker.Dependencies?.Begin();
        return worker.Dependencies;
    }

    private static InstructionModuleTarget View(InstructionModuleTarget target, UnitDependencyLog? log) =>
        log is null ? target : UnitTargetViews.Recording(target, log);

    private static IFunctionIndexResolver Indices(IFunctionIndexResolver indices, UnitDependencyLog? log) =>
        log is null ? indices : UnitTargetViews.Recording(indices, log);

    private static ManagedBodyEmission End(UnitDependencyLog? log, ManagedBodyEmission emission) =>
        log is null ? emission : emission with { Dependencies = log.End() };

    // A window is consumed while the workers emit the next: consuming (with compiled units on, capturing each body's
    // unit) took 58 s of the issue-253 three-app's O0 emission on the calling thread while the workers waited. A window
    // is emitted only once the one before it is replayed and its layouts published, and bodies are consumed in order,
    // so the module is what consuming each window before emitting the next gives.
    internal void Run(int count, Action<int, ManagedBodyEmission> consume,
        Action<int, IReadOnlyList<ManagedBodyEmission>>? prepare, Func<ManagedBodyWorker, int, ManagedBodyEmission> emit)
    {
        ArgumentNullException.ThrowIfNull(consume);
        if (count == 0) return;
        var window = new EmittedWindow(0, Math.Min(Window, count));
        Emit(window, emit, alongside: null);
        while (true)
        {
            var results = Finish(window);
            var start = window.Start;
            void Consume()
            {
                prepare?.Invoke(start, results);
                for (var offset = 0; offset < results.Length; offset++)
                    consume(start + offset, results[offset]);
            }
            var nextStart = start + results.Length;
            if (nextStart >= count)
            {
                Consume();
                return;
            }
            window = new EmittedWindow(nextStart, Math.Min(Window, count - nextStart));
            Emit(window, emit, Consume);
        }
    }

    // The bodies of a window, emitted in parallel, with the work alongside them when there is any. One worker works
    // on the calling thread, as hosts without threads require, after the work alongside.
    private void Emit(EmittedWindow window, Func<ManagedBodyWorker, int, ManagedBodyEmission> emit, Action? alongside)
    {
        var next = -1;
        void Work(ManagedBodyWorker worker)
        {
            while (true)
            {
                var index = Interlocked.Increment(ref next);
                if (index >= window.Count) return;
                window.Owners[index] = worker;
                try
                {
                    worker.Logger.BeginMethod(window.Start + index);
                    try { window.Results[index] = emit(worker, window.Start + index); }
                    finally { worker.Logger.EndMethod(); }
                }
                catch (Exception exception)
                {
                    window.Failures[index] = ExceptionDispatchInfo.Capture(
                        exception);
                }
            }
        }
        if (workers.Length == 1 || window.Count <= 1 && alongside is null)
        {
            alongside?.Invoke();
            Work(workers[0]);
            return;
        }
        // Large-stack threads: emitting a method recurses as deep as its code nests. The work alongside is the first
        // item, so its failure is the one thrown.
        var threads = Math.Min(workers.Length, window.Count);
        if (alongside is null)
        {
            LargeStackThreads.Run(threads, workerIndex => Work(workers[workerIndex]));
            return;
        }
        LargeStackThreads.Run(threads + 1, item =>
        {
            if (item == 0) alongside();
            else Work(workers[item - 1]);
        });
    }

    // An emitted window's logs replayed in order and the layouts the workers added published; its first failure is
    // thrown after the logs up to it.
    private ManagedBodyEmission[] Finish(EmittedWindow window)
    {
        var failedIndex = Array.FindIndex(window.Failures,
            failure => failure is not null);
        var logLimit = failedIndex < 0 ? window.Count : failedIndex + 1;
        for (var index = 0; index < logLimit; index++)
            window.Owners[index]!.Logger.Replay(window.Start + index);
        if (failedIndex >= 0)
            window.Failures[failedIndex]!.Throw();
        forks.Publisher.Publish();
        return window.Results;
    }

    private sealed class EmittedWindow(int start, int count)
    {
        public int Start { get; } = start;

        public int Count { get; } = count;

        public ManagedBodyEmission[] Results { get; } = new ManagedBodyEmission[count];

        public ManagedBodyWorker?[] Owners { get; } = new ManagedBodyWorker?[count];

        public ExceptionDispatchInfo?[] Failures { get; } = new ExceptionDispatchInfo?[count];
    }

    public void Dispose()
    {
        foreach (var worker in workers)
            worker.Dispose();
    }
}
