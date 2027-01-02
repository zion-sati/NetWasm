// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices
{
    using CommandLine;
    using WebAssembly;
    using Threading.Tasks;
    using TimeZones;

    internal readonly struct PlatformTimestamp
    {
        internal PlatformTimestamp(ulong seconds, uint nanoseconds)
        {
            if (nanoseconds >= 1_000_000_000)
            {
                throw new ArgumentException();
            }
            Seconds = seconds;
            Nanoseconds = nanoseconds;
        }

        internal ulong Seconds { get; }
        internal uint Nanoseconds { get; }
    }

    internal interface IPlatformUtcClockSource
    {
        PlatformTimestamp GetUtcTime();
    }

    internal interface IPlatformMonotonicClockSource
    {
        ulong GetMonotonicTime();
    }

    // Scheduled work's handle. Its one verb is not IDisposable.Dispose: at O0 an interface call
    // dispatches to every allocated implementation, so a handle that reaches host imports must not
    // answer the program's own Dispose calls (the levels lane checks O0's imports equal O1's).
    internal interface IPlatformSchedule
    {
        // Stops the work if it has not run; a second call does nothing.
        void Cancel();
    }

    internal interface IPlatformScheduler
    {
        // Work to run after a delay; the delay machinery is reached only through it.
        IPlatformSchedule Schedule(Action continuation, ulong delayNanoseconds);

        // Work to run as soon as the loop takes it, with no delay.
        IPlatformSchedule Post(Action continuation);
    }

    internal static class WasiPlatformServicesComposition
    {
        internal static ILocalTimeOffsetResolver CreateLocalTimeOffsetResolver() =>
            new UtcLocalTimeOffsetResolver();

        internal static ILocalTimePreflightValidator CreateLocalTimePreflightValidator() =>
            new LocalTimePreflightValidator(
                new EnvironmentVariableReader(PlatformServices.ProcessEnvironment),
                new TimeZoneAssetSource(
                    ProgramSidecars.FileName(".tz-info") ?? "",
                    new TimeZoneAssetFileOpener(
                        new WasiPreopenedDirectorySource(new WasiPreopensInvoker()),
                        CreateReadOnlyFileOpener(),
                        CreateReadOnlyFileReader()),
                    new TimeZoneAssetParser(),
                    new TimeZoneDefinitionResolverFactory(new TimeZoneInfoTzifReader(new TimeZoneTzifReader()))),
                new LocalTimeOffsetResolverFactory(new TimeZoneTransitionResolver()),
                new UtcLocalTimeOffsetResolver(),
                new LocalTimeOffsetResolverInstaller(),
                new TimeZoneCatalogSnapshotInstaller());

        internal static Sidecars.ISymbolSidecarLoader CreateTypeSymbolLoader() =>
            CreateSymbolSidecarLoader(
                new Sidecars.TypeSymbolInstaller(),
                ".type-symbols",
                Sidecars.SymbolSidecar.TypeKind,
                "type names read as type#<id>");

        internal static Sidecars.ISymbolSidecarLoader CreateMethodSymbolLoader() =>
            CreateSymbolSidecarLoader(
                new Sidecars.MethodSymbolInstaller(new Sidecars.RuntimeMethodSymbolRegistrar()),
                ".method-symbols",
                Sidecars.SymbolSidecar.MethodKind,
                "stack frames read as method#<id>");

        private static Sidecars.ISymbolSidecarLoader CreateSymbolSidecarLoader(
            Sidecars.ISymbolSidecarInstaller installer,
            string suffix,
            ushort kind,
            string consequence) =>
            new Sidecars.SymbolSidecarLoader(
                CreateSymbolSidecarReader(kind),
                new Sidecars.SymbolSidecarParser(),
                installer,
                new Sidecars.ProgramStandardErrorWriter(),
                suffix,
                kind,
                consequence);

        // The JavaScript host that NetWasm writes already has the file; any other host only mounts it.
        private static Sidecars.ISidecarFileReader CreateSymbolSidecarReader(ushort kind) =>
            PlatformWorld.HostGivesSymbols()
                ? new Sidecars.HostSidecarFileReader(kind)
                : new Sidecars.WasiSidecarFileReader(
                    new WasiPreopenedDirectorySource(new WasiPreopensInvoker()),
                    CreateReadOnlyFileOpener(),
                    CreateReadOnlyFileReader());

        private static IReadOnlyFileOpener CreateReadOnlyFileOpener() =>
            new WasiReadOnlyFileOpener(new WasiDescriptorOpenInvoker(
                new WasiOpenAtInvoker(),
                new Concurrency.SubtaskReturnAwaiter(
                    CreateWaitableEventAwaiter(),
                    new Concurrency.WasiSubtaskDropInvoker()),
                new CanonicalBufferAllocator()));

        private static IReadOnlyFileReader CreateReadOnlyFileReader() =>
            new WasiReadOnlyFileReader(
                new WasiFileStreamOpenInvoker(),
                new WasiFileStreamReadInvoker(),
                new WasiFileStreamReadableDropInvoker(),
                new WasiFileStreamResultReadInvoker(),
                new WasiFileStreamResultDropInvoker(),
                CreateWaitableEventAwaiter(),
                new CanonicalBufferAllocator());

        internal static IManagedEntryPointArgumentSource
            CreateManagedEntryPointArgumentSource(
                IProcessEnvironment commandLine) =>
            new ManagedEntryPointArgumentSource(commandLine);

        internal static CommandWorldScheduler CreateCommandWorldScheduler() =>
            new(
                CreateMonotonicWait(),
                new Concurrency.WasiWaitableSetCreateInvoker(),
                new Concurrency.WasiWaitableJoinInvoker(),
                new Concurrency.WasiSubtaskCancelInvoker(),
                new Concurrency.WasiSubtaskDropInvoker())
            {
                HostCanComplete = PlatformWorld.HasHostEventLoop(),
                // A world without the monotonic clock cannot time a batch.
                Batch = PlatformWorld.HasHostEventLoop() && PlatformWorld.ImportsMonotonicClock()
                    ? new QuantumBatch(new Concurrency.WasiMonotonicWaitInvoker())
                    : UnboundedBatch.Instance,
            };

        internal static Concurrency.IWasiMonotonicWaitInvoker CreateMonotonicWait() =>
            PlatformWorld.ImportsMonotonicClock()
                ? new Concurrency.WasiMonotonicWaitInvoker()
                : new Concurrency.AbsentMonotonicWaitInvoker();

        // A synchronous call's waits. Tokens have timers only where there is an event loop.
        internal static Concurrency.IInterruptibleAwaiter CreateInterruptibleAwaiter(IPlatformScheduler scheduler)
        {
            var awaiter = CreateWaitableEventAwaiter();
            if (scheduler is not CommandWorldScheduler loop)
            {
                return new Concurrency.UninterruptedAwaiter(awaiter);
            }

            var clock = CreateMonotonicWait();
            return new Concurrency.TokenTimedAwaiter(
                awaiter,
                new Concurrency.TokenTimers(
                    loop, new Concurrency.TokenTimerClassifier(), (Concurrency.IWasiMonotonicNowInvoker)clock),
                clock,
                new Concurrency.WasiSubtaskCancelInvoker(),
                new Concurrency.WasiSubtaskDropInvoker());
        }

        internal static IPlatformTimerFactory CreateTimerFactory(
            IPlatformScheduler scheduler) =>
            new PlatformTimerFactory(scheduler);

        internal static Concurrency.WaitableEventAwaiter CreateWaitableEventAwaiter() =>
            new Concurrency.WaitableEventAwaiter(
                new Concurrency.WasiWaitableSetCreateInvoker(),
                new Concurrency.WasiWaitableJoinInvoker(),
                new Concurrency.WasiWaitableSetWaitInvoker());

        // Each standard stream is composed on its own first use, so a program that writes only
        // standard output reaches none of standard error's bindings.
        // Set when a standard stream's writer is composed. They are not generic statics, which the
        // unwritten-static-field fold tracks by definition, so a stream a program never composes
        // leaves its flag unwritten and its process exit compiles no end for it.
        internal static bool StandardOutputComposed;
        internal static bool StandardErrorComposed;

        internal static Output.WasiStreamBlockingOutputWriter<Streams.StandardOutputStreamKind> CreateStandardOutput()
        {
            StandardOutputComposed = true;
            var awaiter = CreateWaitableEventAwaiter();
            return new Output.WasiStreamBlockingOutputWriter<Streams.StandardOutputStreamKind>(
                new Output.WasiOutputStreamResource<Streams.StandardOutputStreamKind>(
                    new Output.WasiOutputStreamOpener<Streams.StandardOutputStreamKind>(
                        new Output.WasiStandardOutputStreamCreateInvoker(),
                        new Output.WasiStandardOutputHandOffInvoker()),
                    CreateOutputStreamCloser(
                        new Output.WasiStandardOutputWritableDropInvoker(),
                        new Output.WasiStandardOutputResultReadInvoker(),
                        new Output.WasiStandardOutputResultDropInvoker(),
                        awaiter)),
                new Output.WasiStandardOutputWriteInvoker(),
                awaiter,
                new Concurrency.WasiThreadYieldInvoker());
        }

        // A JavaScript host that runs a raw module's event loop finishes a write after the export
        // returns; anywhere else the program waits until the host has written its output.
        private static Output.IWasiOutputStreamCloser<TStream> CreateOutputStreamCloser<TStream>(
            Output.IWasiByteStreamWritableDropInvoker<TStream> dropWritable,
            Output.IWasiResultFutureReadInvoker<TStream> readResult,
            Output.IWasiResultFutureDropInvoker<TStream> dropResult,
            Concurrency.IWaitableEventAwaiter awaiter) =>
            PlatformWorld.HasHostEventLoop()
                ? new Output.WasiOutputStreamNonblockingCloser<TStream>(dropWritable, dropResult)
                : new Output.WasiOutputStreamCloser<TStream>(
                    dropWritable, readResult, dropResult, awaiter, new CanonicalBufferAllocator());

        internal static Input.WasiStandardInputReader CreateStandardInput() =>
            new(
                new Input.WasiStandardInputOpenInvoker(),
                new Input.WasiStandardInputReadInvoker(),
                new Input.WasiStandardInputReadableDropInvoker(),
                new Input.WasiStandardInputResultReadInvoker(),
                new Input.WasiStandardInputResultDropInvoker(),
                CreateWaitableEventAwaiter(),
                new CanonicalBufferAllocator());

        internal static Output.WasiStreamBlockingOutputWriter<Streams.StandardErrorStreamKind> CreateStandardError()
        {
            StandardErrorComposed = true;
            var awaiter = CreateWaitableEventAwaiter();
            return new Output.WasiStreamBlockingOutputWriter<Streams.StandardErrorStreamKind>(
                new Output.WasiOutputStreamResource<Streams.StandardErrorStreamKind>(
                    new Output.WasiOutputStreamOpener<Streams.StandardErrorStreamKind>(
                        new Output.WasiStandardErrorStreamCreateInvoker(),
                        new Output.WasiStandardErrorHandOffInvoker()),
                    CreateOutputStreamCloser(
                        new Output.WasiStandardErrorWritableDropInvoker(),
                        new Output.WasiStandardErrorResultReadInvoker(),
                        new Output.WasiStandardErrorResultDropInvoker(),
                        awaiter)),
                new Output.WasiStandardErrorWriteInvoker(),
                awaiter,
                new Concurrency.WasiThreadYieldInvoker());
        }
    }

    // System APIs such as DateTime.UtcNow and Task.Delay are framework-mandated
    // static entry points. This type is their composition boundary, not a
    // service locator: it stores the selected capabilities directly and never
    // resolves a service by type or name.
    internal static class PlatformServices
    {
        private static NetWasmPlatform? _platform;
        private static IStandardStreams? _standardStreams;
        private static IClock? _clock;
        private static IRandomSource? _random;
        private static IProcessEnvironment? _processEnvironment;
        private static IProcessExit? _processExit;
        private static IFileSystem? _fileSystem;
        private static INetwork? _network;
        private static IManagedEntryPointArgumentSource? _managedEntryPointArguments;
        private static CommandWorldScheduler? _commandScheduler;
        private static IPlatformScheduler? _scheduler;
        private static bool _schedulerRunsPostedWork;
        private static IPlatformTimerFactory? _timerFactory;
        private static ILocalTimeOffsetResolver? _localTimeOffsets;
        private static TimeZoneCatalogSnapshot? _timeZoneCatalogSnapshot;
        private static bool _localTimeReady;

        // The program's platform (PlatformServiceBindings), created on first use; each facade is
        // read from it once, when the program first uses that area.
        internal static NetWasmPlatform Platform => _platform ??= PlatformServiceBindings.CreatePlatform();

        internal static IStandardStreams StandardStreams => _standardStreams ??= Platform.StandardStreams;

        internal static IClock Clock => _clock ??= Platform.Clock;

        internal static IRandomSource Random => _random ??= Platform.Random;

        internal static IProcessEnvironment ProcessEnvironment => _processEnvironment ??= Platform.ProcessEnvironment;

        internal static IProcessExit ProcessExit => _processExit ??= Platform.ProcessExit;

        internal static IFileSystem FileSystem => _fileSystem ??= Platform.FileSystem;

        internal static INetwork Network => _network ??= Platform.Network;

        internal static string[] ReadCommandLineArguments() => ProcessEnvironment.GetArguments();

        internal static IManagedEntryPointArgumentSource ManagedEntryPointArguments =>
            _managedEntryPointArguments ??=
                WasiPlatformServicesComposition.CreateManagedEntryPointArgumentSource(ProcessEnvironment);

        internal static string[] ReadManagedEntryPointArguments() =>
            ManagedEntryPointArguments.Read();

        // What a Main(string[]) that never reads its parameter receives: nothing can observe the
        // array, so the command line goes unread, as for a parameterless Main.
        internal static string[] IgnoredManagedEntryPointArguments() => null!;

        internal static IPlatformScheduler Scheduler
        {
            get
            {
                if (_scheduler == null)
                {
                    ComposeSchedulers();
                }
                return _scheduler!;
            }
        }

        // Whether work posted to Scheduler ever runs. Nothing pumps the loop of a WASI module without one, so a queue of
        // work for it would only keep that work alive.
        internal static bool SchedulerRunsPostedWork
        {
            get
            {
                if (_scheduler == null)
                {
                    ComposeSchedulers();
                }
                return _schedulerRunsPostedWork;
            }
        }

        internal static IPlatformTimerFactory TimerFactory =>
            _timerFactory ??=
                WasiPlatformServicesComposition.CreateTimerFactory(Scheduler);

        // Local time is read at first use (no startup preflight runs, so a component can be instantiated without
        // waiting), and these two are its only readers. The preflight installs both, so each loads it only while
        // its own value is not installed yet.
        internal static ILocalTimeOffsetResolver LocalTimeOffsets
        {
            get
            {
                if (_localTimeOffsets == null)
                {
                    EnsureLocalTimeReady();
                }
                return _localTimeOffsets ??= WasiPlatformServicesComposition.CreateLocalTimeOffsetResolver();
            }
        }

        internal static void UseLocalTimeOffsetResolver(
            ILocalTimeOffsetResolver resolver)
        {
            _localTimeOffsets = resolver ?? throw new ArgumentNullException();
        }

        internal static TimeZoneCatalogSnapshot TimeZoneCatalogSnapshot
        {
            get
            {
                if (_timeZoneCatalogSnapshot == null)
                {
                    EnsureLocalTimeReady();
                }
                return _timeZoneCatalogSnapshot ??=
                    new TimeZoneCatalogSnapshot(null, null, new UnavailableTimeZoneAssetSource());
            }
        }

        internal static void UseTimeZoneCatalogSnapshot(
            TimeZoneCatalogSnapshot snapshot)
        {
            _timeZoneCatalogSnapshot = snapshot ?? throw new ArgumentNullException();
        }

        // The local time zone comes from WASI's environment (TZ) and the time zone asset; a plain
        // core module has neither, so its local time is UTC.
        internal static void PreflightLocalTime()
        {
            if (PlatformWorld.ProvidesWasi())
            {
                WasiPlatformServicesComposition.CreateLocalTimePreflightValidator().Validate();
            }
        }

        // A component runs its own event loop on the Component Model's waitable sets; a core
        // module has none and defers work it cannot wait for.
        private static void ComposeSchedulers()
        {
            if (!PlatformWorld.ImportsEventLoop())
            {
                // A plain core module runs its ready work itself and takes delays from the
                // program's timer binding; a raw module without a world defers its work.
                if (PlatformWorld.ProvidesWasi())
                {
                    _scheduler = new UnpumpedScheduler();
                }
                else
                {
                    _scheduler = new CoreModuleScheduler(Platform.Timers);
                    _schedulerRunsPostedWork = true;
                }
            }
            else
            {
                var scheduler = WasiPlatformServicesComposition.CreateCommandWorldScheduler();
                _scheduler = scheduler;
                _commandScheduler = scheduler;
                _schedulerRunsPostedWork = true;
            }
        }

        // A process entry calls one of these after Main returns: an int Main's result is the exit
        // code, any other Main's is Environment.ExitCode. The standard streams the process opened
        // end, as an operating system closes a process's descriptors at exit, and a non-zero exit
        // code ends the process with that code, which wasi:cli/run's result cannot carry.
        internal static void RunProcessExit()
        {
            if (AppContext.HasProcessExitHandlers)
            {
                ExitThroughHandlers(Environment.s_latchedExitCode);
                return;
            }

            EndOpenedStandardStreams();
            if (Environment.s_latchedExitCode != 0 && PlatformWorld.ImportsProcessExit())
            {
                ProcessExit.Exit(Environment.s_latchedExitCode);
            }
        }

        // A world without wasi:cli/exit leaves an int Main's result to wasi:cli/run's result,
        // which carries only success or failure.
        internal static void RunProcessExit(int exitCode)
        {
            if (AppContext.HasProcessExitHandlers)
            {
                ExitThroughHandlers(exitCode);
                return;
            }

            EndOpenedStandardStreams();
            if (exitCode != 0 && PlatformWorld.ImportsProcessExit())
            {
                ProcessExit.Exit(exitCode);
            }
        }

        // A handler may set the exit code, from Main's to zero too, which the caller, still holding Main's, would not see.
        private static void ExitThroughHandlers(int mainExitCode)
        {
            var exitCode = RaiseProcessExit(mainExitCode);
            EndOpenedStandardStreams();
            if ((exitCode != 0 || mainExitCode != 0) && PlatformWorld.ImportsProcessExit())
            {
                ProcessExit.Exit(exitCode);
            }
        }

        // As .NET's: a handler reads the code the process exits with in Environment.ExitCode, and what the handlers leave
        // there is what it exits with.
        private static int RaiseProcessExit(int exitCode)
        {
            Environment.s_latchedExitCode = exitCode;
            AppContext.OnProcessExit();
            return Environment.s_latchedExitCode;
        }

        // The standard streams the process opened end, standard output's then standard error's:
        // each stream keeps its own list (Output.WasiOutputStreamResource<TStream>).
        private static void EndOpenedStandardStreams()
        {
            if (WasiPlatformServicesComposition.StandardOutputComposed)
            {
                Output.WasiOutputStreamResource<Streams.StandardOutputStreamKind>.EndOpened();
            }

            if (WasiPlatformServicesComposition.StandardErrorComposed)
            {
                Output.WasiOutputStreamResource<Streams.StandardErrorStreamKind>.EndOpened();
            }
        }

        // Environment.Exit: the process ends here, whatever the code.
        [Diagnostics.CodeAnalysis.DoesNotReturn]
        internal static void ExitProcess(int exitCode) =>
            EndProcess(AppContext.HasProcessExitHandlers ? RaiseProcessExit(exitCode) : exitCode);

        [Diagnostics.CodeAnalysis.DoesNotReturn]
        private static void EndProcess(int exitCode)
        {
            EndOpenedStandardStreams();
            ProcessExit.Exit(exitCode);
            throw new Diagnostics.UnreachableException("The platform returned from its process exit.");
        }

        // Environment.FailFast: the report goes to standard error, bypassing Console, and the process
        // ends as an abort ends .NET on Linux, with exit status 134. An exit, unlike an exception,
        // cannot be caught, and ProcessExit's handlers do not run.
        [Diagnostics.CodeAnalysis.DoesNotReturn]
        internal static void FailProcess(string report)
        {
            StandardStreams.WriteError(Text.Encoding.UTF8.GetBytes(report));
            EndProcess(134);
        }

        private static ComponentExportTask? _exportTask;

        internal static ComponentExportTask ExportTask => _exportTask ??= new ComponentExportTask(
            CommandSchedulerForCallbacks,
            static () => _commandScheduler?.AwaitPending() ?? 0,
            new Concurrency.ComponentBackpressure());

        // A synchronous binding call (CanonicalAbi.RunSynchronously): the stream copies its arguments start are
        // deferred until its subtask has started, since the callee reads them only then. Futures stay on the event loop.
        // Its token ends the waits for them.
        internal sealed class SynchronousLowering
        {
            private readonly System.Collections.Generic.List<Action> _deferred = [];
            private Threading.CancellationToken _token;

            internal void EndWith(Threading.CancellationToken cancellationToken) => _token = cancellationToken;

            internal bool HasEnded() => _token.IsCancellationRequested;

            internal void Defer(Action copy) => _deferred.Add(copy);

            internal void RunDeferred()
            {
                for (var index = 0; index < _deferred.Count; index++)
                {
                    _deferred[index]();
                }

                _deferred.Clear();
            }
        }

        private static SynchronousLowering? s_synchronousLowering;
        private static Concurrency.ISubtaskReturnAwaiter? s_synchronousSubtasks;
        // Made by the first synchronous call, so that a program without one carries neither.
        private static Concurrency.IInterruptibleAwaiter? s_interruptible;
        private static Concurrency.IInterruptibleSubtaskAwaiter? s_interruptibleSubtasks;

        internal static SynchronousLowering? CurrentSynchronousLowering => s_synchronousLowering;

        internal static T RunSynchronously<T>(Func<Task<T>> call)
        {
            ArgumentNullException.ThrowIfNull(call);
            s_interruptible ??= WasiPlatformServicesComposition.CreateInterruptibleAwaiter(Scheduler);
            var previous = s_synchronousLowering;
            var scope = new SynchronousLowering();
            s_synchronousLowering = scope;
            Task<T> task;
            try
            {
                task = call();
                scope.RunDeferred();
            }
            finally
            {
                s_synchronousLowering = previous;
            }

            if (!task.IsCompleted)
            {
                throw new PlatformNotSupportedException(
                    "A synchronous call awaited work other than the platform's I/O, which only the event loop completes; use the asynchronous API.");
            }

            return task.GetAwaiter().GetResult();
        }

        // Thread.Sleep: wasi:clocks/monotonic-clock's wait-for, waited for in place as synchronous I/O waits, so
        // nothing spins and the event loop does not run meanwhile. A world without the clock throws.
        internal static void BlockFor(ulong nanoseconds)
        {
            Concurrency.IWasiMonotonicWaitInvoker clock = PlatformWorld.ImportsMonotonicClock()
                ? new Concurrency.WasiMonotonicWaitInvoker()
                : new Concurrency.AbsentMonotonicWaitInvoker();
            var status = clock.WaitFor(nanoseconds);
            if ((status & 0xF) == 2)
            {
                return;
            }

            (s_synchronousSubtasks ??= new Concurrency.SubtaskReturnAwaiter(
                WasiPlatformServicesComposition.CreateWaitableEventAwaiter(),
                new Concurrency.WasiSubtaskDropInvoker())).AwaitReturn(status);
        }

        // An async-lowered import's status: RETURNED is complete; otherwise its subtask joins the
        // event loop's waitable set and the task completes when it returns, in a later callback.
        // In a synchronous call the deferred copies run and the subtask is waited for in place.
        internal static Task AwaitSubtask(int status)
        {
            if ((status & 0xF) == 2)
            {
                s_synchronousLowering?.RunDeferred();
                return Task.CompletedTask;
            }

            if (s_synchronousLowering is { } synchronous)
            {
                synchronous.RunDeferred();
                (s_synchronousSubtasks ??= new Concurrency.SubtaskReturnAwaiter(
                    WasiPlatformServicesComposition.CreateWaitableEventAwaiter(),
                    new Concurrency.WasiSubtaskDropInvoker())).AwaitReturn(status);
                return Task.CompletedTask;
            }

            if (Scheduler is not CommandWorldScheduler loop)
            {
                throw new PlatformNotSupportedException(
                    "An asynchronous import needs the Component Model's event loop, which a core module does not have.");
            }

            var completion = new TaskCompletionSource();
            loop.Track(completion.SetResult, status);
            return completion.Task;
        }

        // As AwaitSubtask, for a caller that may cancel: gives the subtask's final state.
        internal static Task<int> AwaitSubtask(int status, Threading.CancellationToken cancellationToken)
        {
            if (s_synchronousLowering is { } synchronous)
            {
                synchronous.EndWith(cancellationToken);
                synchronous.RunDeferred();
                s_interruptibleSubtasks ??= new Concurrency.InterruptibleSubtaskAwaiter(
                    s_interruptible!, new Concurrency.WasiSubtaskCancelInvoker(), new Concurrency.WasiSubtaskDropInvoker());
                return Task.FromResult(s_interruptibleSubtasks.AwaitFinalState(status, synchronous.HasEnded));
            }

            if ((status & 0xF) == SubtaskReturned)
            {
                return Task.FromResult(SubtaskReturned);
            }

            return Concurrency.CancellableWait.ForSubtask(EventLoopFor("An asynchronous import"), status >> 4)
                .EndFromLoopWith(cancellationToken);
        }

        // Whether AwaitSubtask waits for nothing, or waits in place.
        internal static bool SubtaskEndsInPlace(int status) =>
            (status & 0xF) == SubtaskReturned || s_synchronousLowering is not null;

        internal static Concurrency.CancellableWait? CancellableCopy(int waitable, Func<int> cancelCopy) =>
            s_synchronousLowering is null
                ? Concurrency.CancellableWait.ForCopy(EventLoopFor("An asynchronous stream"), waitable, cancelCopy)
                : null;

        // Waits in place for a copy, and cancels it at `ended`: its result. Before the first synchronous call no token's
        // timer runs during the wait, so nothing can end it. A wait that a token's callback ends with an exception cancels the
        // copy too; one that is refused does not.
        internal static int AwaitCopyInPlace(int waitable, Func<bool> ended, Func<int> cancelCopy)
        {
            if (s_interruptible is not { } awaiter)
            {
                return unchecked((int)WasiPlatformServicesComposition.CreateWaitableEventAwaiter().Await(waitable));
            }

            bool copied;
            uint result;
            try
            {
                copied = awaiter.TryAwait(waitable, ended, out result);
            }
            catch (Exception exception) when (!IsRefusedWait(exception))
            {
                cancelCopy();
                throw;
            }

            return copied ? unchecked((int)result) : cancelCopy();
        }

        // Whether a wait in place was refused: by a synchronous export, where cancelling would trap, or by a host that cannot
        // suspend the program, which has ended the operation itself. The program's own code runs during the wait only in a
        // token's timer, whose exceptions are none of these whatever their type.
        internal static bool IsRefusedWait(Exception exception) =>
            exception is InvalidOperationException or PlatformNotSupportedException &&
            !ReferenceEquals(exception, Concurrency.TokenTimers.Failure);

        internal const int SubtaskReturned = 2;
        internal const int SubtaskCancelledBeforeStarted = 3;

        internal static CommandWorldScheduler EventLoopFor(string operation) =>
            Scheduler as CommandWorldScheduler ?? throw new PlatformNotSupportedException(
                operation + " needs the Component Model's event loop, which a core module does not have.");

        // A stream or future copy's status: BLOCKED (-1) completes with the result its event
        // carries; any other status is already the copy's result.
        internal static Task<int> AwaitCopy(int waitable, int status)
        {
            if (status != -1)
            {
                return Task.FromResult(status);
            }

            if (s_synchronousLowering is not null)
            {
                return Task.FromResult(unchecked((int)WasiPlatformServicesComposition.CreateWaitableEventAwaiter().Await(waitable)));
            }

            return AwaitCopyOnEventLoop(waitable, status);
        }

        // A copy the event loop completes even in a synchronous call: a future's, whose other end may wait for the
        // call to return.
        internal static Task<int> AwaitCopyOnEventLoop(int waitable, int status)
        {
            if (status != -1)
            {
                return Task.FromResult(status);
            }

            if (Scheduler is not CommandWorldScheduler loop)
            {
                throw new PlatformNotSupportedException(
                    "An asynchronous stream or future needs the Component Model's event loop, which a core module does not have.");
            }

            var completion = new TaskCompletionSource<int>();
            loop.TrackCopy(payload => completion.SetResult(unchecked((int)payload)), waitable);
            return completion.Task;
        }

        // A callback-lifted entry's start and callbacks: the event loop runs in the host's callbacks
        // instead of blocking. A world without the event loop can only complete a finished task.
        internal static int StartEntryPoint(Task task)
        {
            if (task == null)
            {
                throw new ArgumentNullException();
            }

            return task.IsCompleted ? 0 : CommandSchedulerForCallbacks().Start(task);
        }

        internal static int DeliverEntryPointEvent(Task task, int eventCode, int waitable, uint payload) =>
            CommandSchedulerForCallbacks().Deliver(task, eventCode, waitable, payload);

        // A JavaScript module's event loop, which its host runs after each call into the module.
        // A module that never scheduled anything has nothing to run.
        internal static int RunHostEventLoop() => _commandScheduler?.RunHost() ?? 0;

        internal static int DeliverHostEventLoopEvent(int eventCode, int waitable, uint payload)
        {
            if (_commandScheduler == null)
            {
                throw new InvalidOperationException("The event loop received an event for no scheduled work.");
            }

            return _commandScheduler.DeliverHost(eventCode, waitable, payload);
        }

        private static CommandWorldScheduler CommandSchedulerForCallbacks()
        {
            if (!PlatformWorld.ImportsEventLoop())
            {
                throw new PlatformNotSupportedException(
                    "The asynchronous entry point cannot complete: a core module has no event loop.");
            }

            // An entry point that so far only awaits its host, such as a JavaScript promise, has
            // scheduled nothing; the event loop still decides whether it can complete.
            _ = Scheduler;
            var loop = _commandScheduler!;
            if (!_loopCollects)
            {
                _loopCollects = true;
                // The loop gives its collector the time it waits, once it runs in callbacks. A JavaScript
                // host collects for its module itself, and a loop without a clock has no timers; a program
                // that never runs callbacks never reaches this.
                if (PlatformWorld.ImportsMonotonicClock() && !PlatformWorld.HasHostEventLoop())
                {
                    loop.CollectWith(new Concurrency.EventLoopCollection(
                        loop,
                        new WasiMonotonicClock(new WasiMonotonicClockSource()),
                        new Concurrency.RuntimeIdleCollector()));
                }
            }

            return loop;
        }

        private static bool _loopCollects;

        internal static void EnsureLocalTimeReady()
        {
            if (_localTimeReady)
            {
                return;
            }
            PreflightLocalTime();
            _localTimeReady = true;
        }

    }
}
