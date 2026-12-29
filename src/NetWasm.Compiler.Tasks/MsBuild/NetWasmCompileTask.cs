// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tasks.MsBuild;

// Runs nwc, the NetWasm compiler, as the Csc task runs csc: every option goes in
// a response file, and each line nwc writes is logged, its banner and stages at
// high importance and its "error NW1234: message" lines as errors.
public sealed class NetWasmCompileTask : ToolTask
{
    public NetWasmCompileTask() => LogStandardErrorAsError = true;

    // nwc's native executable, which the host tools provide, or nwc.dll, which
    // the dotnet host on the PATH runs, as a source build does.
    [Required]
    public string CompilerPath { get; set; } = string.Empty;

    [Required]
    public string InputAssemblyPath { get; set; } = string.Empty;

    [Required]
    public string CoreModulePath { get; set; } = string.Empty;

    [Required]
    public string RuntimeLayoutPath { get; set; } = string.Empty;

    [Required]
    public string InteropManifestPath { get; set; } = string.Empty;

    [Required]
    public string CompilerMetadataPath { get; set; } = string.Empty;

    [Required]
    public string NativeCallbackObjectPath { get; set; } = string.Empty;

    // Where nwc caches the compiled metadata of unchanged references.
    [Required]
    public string IntermediateDirectory { get; set; } = string.Empty;

    [Required]
    public string WasmToolsNodePath { get; set; } = string.Empty;

    [Required]
    public string WasmToolsCommandPath { get; set; } = string.Empty;

    [Required]
    public string WasmToolsModulePath { get; set; } = string.Empty;

    // The host tools' native wasm-tools of the same release, which nwc runs in place of the WASI one.
    public string NativeWasmToolsPath { get; set; } = string.Empty;

    public ITaskItem[] References { get; set; } = [];

    // Reference facades the compiler reads for type-forwarding metadata and never executes. One that also
    // appears in References is compiled as metadata only.
    public ITaskItem[] MetadataReferences { get; set; } = [];

    private readonly CompilerReferenceOriginReader _referenceOrigins = new();

    private readonly CompilerOriginalContractReferenceReader _originalContracts = new();
    public ITaskItem[] Sources { get; set; } = [];
    public string Target { get; set; } = "wasm32";
    public string? TypeSymbolsPath { get; set; }
    public string? MethodSymbolsPath { get; set; }
    public string? DiagnosticTracePath { get; set; }
    public string? DiagnosticLogPath { get; set; }

    // The least severe entries the diagnostic log keeps; nwc keeps Debug and up unless this says otherwise.
    public string? DiagnosticLogLevel { get; set; }
    public string? WitPath { get; set; }
    public string? WitWorld { get; set; }
    // Modules the project's native archives import from (<NetWasmImportModule>).
    public ITaskItem[] ImportModules { get; set; } = [];
    // The program's <NativeLibrary> items. With LinkedNativeOnly, a P/Invoke into a library none of them names for
    // the target (NetWasmLibraryName) compiles to a body that throws DllNotFoundException, as Mono's WebAssembly
    // build fails calls into modules it does not link.
    public ITaskItem[] NativeLibraries { get; set; } = [];
    public bool LinkedNativeOnly { get; set; }
    // A list of calls that call another method instead, which an earlier build step wrote; empty for none.
    public string? CallReplacementsPath { get; set; }
    // NetWasmMissingApiAsError: a reached method naming a member its declaring type lacks fails the compile, rather
    // than compiling to a body that throws MissingMethodException or MissingFieldException.
    public bool MissingApiAsError { get; set; }
    // NetWasmJavaScriptInteropAsError: a program no JavaScript host runs fails the compile if it reaches JavaScript
    // interop, rather than compiling it to throw PlatformNotSupportedException.
    public bool JavaScriptInteropAsError { get; set; }
    // NetWasmBarebones: a program without exceptions, whose failed checks trap.
    public bool Barebones { get; set; }
    // NetWasmReceiverFlowAudit: a qualification build whose precise dispatch sites fail fast on a receiver outside
    // the receiver flow analysis's set.
    public bool ReceiverFlowAudit { get; set; }

    // NetWasmValueSetAudit: a qualification build that fails where code runs that no value was found to run.
    public bool ValueSetAudit { get; set; }

    // NetWasmHotReload: the assemblies the solution builds, whose methods a patch may replace in the running program.
    public ITaskItem[] HotReloadAssemblies { get; set; } = [];

    // The project's RuntimeHostConfigurationOption items; those marked Trim="true" with a Boolean value are folded,
    // as ILLink folds them.
    public ITaskItem[] RuntimeHostConfigurationOptions { get; set; } = [];
    public string? ProjectDirectory { get; set; }
    public string? PathMap { get; set; }
    public bool EmitStackTrace { get; set; }
    public string TypeNames { get; set; } = string.Empty;
    // The collector the program will run with (NetWasmGarbageCollector); empty for the runtime pack's default.
    public string? GarbageCollector { get; set; }
    public bool StructuredDiagnostics { get; set; }
    // Keep and reuse compiled units (NetWasmCompiledUnits: on by default at O0), and verify reused ones.
    // "true" or "false"; empty leaves nwc's default (on at O0).
    public string? CompiledUnits { get; set; }
    public bool VerifyCompiledUnits { get; set; }
    // NetWasmCompileTimings: nwc writes the time each compiler stage took (-timings+).
    public bool Timings { get; set; }
    // Leave the module as it was and write what a program that starts from it needs beside it, where the edit allows.
    public bool LoadPatch { get; set; }

    /// <summary>The file that names the project's loaded compiler, which does the compile where it can; empty for a build that uses none.</summary>
    public string? LoadedCompilerNotePath { get; set; }

    /// <summary>The file the development server keeps while it runs: a loaded compiler ends with that server.</summary>
    public string? LoadedCompilerServerPath { get; set; }

    /// <summary>Whether this build ended a loaded compiler, for which another <c>nwc</c> may still have waited.</summary>
    public bool LoadedCompilerEnded { get; set; }

    /// <summary>Where to leave the arguments for the edits after this build, in the folder that they get; empty for a build without them.</summary>
    public string? EditArgumentsPath { get; set; }

    /// <summary>Why there are no such arguments, or empty. The build is as good as any other.</summary>
    [Output]
    public string EditArgumentsFailure { get; private set; } = string.Empty;

    // NetWasmMaxCpuCount: the most cores nwc runs on; empty for all of them.
    public string MaxCpuCount { get; set; } = string.Empty;
    // Cut lazily loaded pieces (NetWasmCodeSplitting; docs/code-splitting.md).
    public bool CodeSplitting { get; set; }
    // Vector operations whose results may depend on the hardware use relaxed SIMD.
    public bool RelaxedSimd { get; set; }
    public bool CompileAsLibrary { get; set; }
    // A plain core module of the selected WIT world, without WASI (-target:coremodule).
    public bool PlainCoreModule { get; set; }
    public bool UseJavaScriptExportBoundary { get; set; }
    // The JavaScript host's own files, which answer at once, are the only ones the program can use.
    public bool HostFilesAnswerAtOnce { get; set; }
    // The JavaScript host is one that the build writes, which takes console output with one call.
    public bool HostTakesOutput { get; set; }
    // The JavaScript host is one that the build writes, which gives the program its symbols files with one call.
    public bool HostGivesSymbols { get; set; }
    public bool NoLogo { get; set; }
    public string Optimization { get; set; } = "Oz";
    public string ManagedLoopInvariantFieldHoisting { get; set; } = "Auto";
    public string ManagedStaticDataViewElimination { get; set; } = "Auto";
    public string ManagedAddressTakenValuePromotion { get; set; } = "Auto";
    public string ManagedMethodInlining { get; set; } = "Auto";
    public string ManagedBranchPrefixDuplication { get; set; } = "Auto";
    public string ManagedScalarCallPreservation { get; set; } = "Auto";
    public string ManagedArrayBoundsCheckElimination { get; set; } = "Auto";
    public string ManagedLoopUnrolling { get; set; } = "Auto";
    public string ManagedConstantArgumentPropagation { get; set; } = "Auto";
    public string ManagedStaticArrayPopulationElimination { get; set; } = "Auto";
    public string ManagedConstantCallFolding { get; set; } = "Auto";
    public string ManagedSwitchBitTests { get; set; } = "Auto";
    public string ManagedDevirtualization { get; set; } = "Auto";
    public string ManagedAllocationElimination { get; set; } = "Auto";
    public string ManagedLoopRotation { get; set; } = "Auto";
    public string ManagedArrayStoreCheckElimination { get; set; } = "Auto";
    public string ManagedDispatcherElimination { get; set; } = "Auto";
    public string ManagedEmptyFinallyRemoval { get; set; } = "Auto";
    public string ManagedStructScalarReplacement { get; set; } = "Auto";
    public string ManagedAllocationScalarReplacement { get; set; } = "Auto";
    public string ManagedIdempotentLoopCollapse { get; set; } = "Auto";
    public string ManagedLoopStoreForwarding { get; set; } = "Auto";
    public string ManagedArrayLoopIdioms { get; set; } = "Auto";
    public string ManagedLoopVectorization { get; set; } = "Auto";
    public string ManagedPureCallReuse { get; set; } = "Auto";
    public string ManagedFieldLoadReuse { get; set; } = "Auto";
    public string ManagedConditionalStoreMerging { get; set; } = "Auto";
    public string ManagedInlineArrayData { get; set; } = "Auto";
    public string ManagedQuotientReuse { get; set; } = "Auto";
    public string ManagedIntegerCheckElimination { get; set; } = "Auto";
    public string ManagedLoopInvariantExpressionHoisting { get; set; } = "Auto";
    public string ManagedMulticastInlineDispatch { get; set; } = "Auto";
    public string ManagedNewObjectNullCheckElimination { get; set; } = "Auto";
    public string ManagedLoopStrengthReduction { get; set; } = "Auto";
    public string ManagedRangeBranchFolding { get; set; } = "Auto";
    public string ManagedUnwrittenStaticFieldFolding { get; set; } = "Auto";

    public string ManagedConditionalSelects { get; set; } = "Auto";

    public string ManagedByRefNullCheckElimination { get; set; } = "Auto";

    public string ManagedKnownArgumentSpecialization { get; set; } = "Auto";

    public string ManagedDeadLoopDeletion { get; set; } = "Auto";
    public string ManagedTailRecursionElimination { get; set; } = "Auto";
    public string ManagedDeadValueElimination { get; set; } = "Auto";
    public string ManagedStaticPreinitialization { get; set; } = "Auto";
    public string ManagedConstantMathFolding { get; set; } = "Auto";

    public string ManagedConditionalLoopVectorization { get; set; } = "Auto";
    public string ManagedUntakenBranchElimination { get; set; } = "Auto";
    public string StartupSnapshot { get; set; } = "Auto";

    protected override string ToolName => "nwc";

    protected override MessageImportance StandardOutputLoggingImportance => MessageImportance.High;

    private bool RunsOnTheDotNetHost => CompilerPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);

    public override bool Execute()
    {
        try
        {
            LimitCores(Environment.ProcessorCount);
        }
        catch (InvalidTaskInputException exception)
        {
            Log.LogError(exception.Message);
            return false;
        }
        Log.LogMessage(
            MessageImportance.High,
            "NetWasm: Compiling {0} for {1}...",
            Path.GetFileName(InputAssemblyPath),
            Target);
        if (!base.Execute())
        {
            return false;
        }
        if (EditArgumentsPath is { Length: > 0 })
        {
            EditArgumentsFailure = EditArgumentsWriter.Write(EditArgumentsPath, EditArguments()) ?? string.Empty;
        }
        Log.LogMessage(MessageImportance.High, "NetWasm: Wrote {0}.", Path.GetFullPath(CoreModulePath));
        return true;
    }

    // The .NET runtime counts this many processors, in decimal, so everything nwc sizes by the processor count
    // follows, the collector's heaps included.
    internal void LimitCores(int processorCount)
    {
        if (MaxCpuCountParser.Parse(MaxCpuCount, processorCount) is { } count)
        {
            EnvironmentVariables = [.. EnvironmentVariables ?? [], $"DOTNET_PROCESSOR_COUNT={count}"];
        }
    }

    internal string FullPathToTool => GenerateFullPathToTool();

    internal string CommandLineCommands => GenerateCommandLineCommands();

    internal string ResponseFileCommands => GenerateResponseFileCommands();

    // Trim="true" options with a Boolean value, the last of each name as MSBuild items resolve, in name order.
    private IEnumerable<(string Name, bool Value)> FoldedFeatureSwitches() => RuntimeHostConfigurationOptions
        .Where(item => string.Equals(item.GetMetadata("Trim"), "true", StringComparison.OrdinalIgnoreCase) &&
            bool.TryParse(item.GetMetadata("Value"), out _))
        .GroupBy(item => item.ItemSpec, StringComparer.Ordinal)
        .Select(group => (group.Key, bool.Parse(group.Last().GetMetadata("Value"))))
        .OrderBy(pair => pair.Key, StringComparer.Ordinal);

    // Every option, as runtimeconfig.json carries it: the last value of each name, in name order.
    private IEnumerable<(string Name, string Value)> RuntimeProperties() => RuntimeHostConfigurationOptions
        .GroupBy(item => item.ItemSpec, StringComparer.Ordinal)
        .Select(group => (group.Key, group.Last().GetMetadata("Value")))
        .OrderBy(pair => pair.Key, StringComparer.Ordinal);

    // The libraries a <NativeLibrary> item provides for this target, each once.
    private IEnumerable<string> LinkedLibraryNames() => LinkedArchives()
        .Select(archive => archive.Library)
        .Distinct(StringComparer.Ordinal)
        .Order(StringComparer.Ordinal);

    // Each <NativeLibrary> archive for this target with its library's name, in item order.
    private IEnumerable<(string Library, string Archive)> LinkedArchives() => NativeLibraries
        .Where(item => item.GetMetadata("WasmTarget") is var target &&
            (string.IsNullOrEmpty(target) || string.Equals(target, Target, StringComparison.OrdinalIgnoreCase)))
        .Select(item => (Library: item.GetMetadata("NetWasmLibraryName"), Archive: item.ItemSpec))
        .Where(archive => !string.IsNullOrWhiteSpace(archive.Library));

    protected override string GenerateFullPathToTool() => RunsOnTheDotNetHost ? "dotnet" : CompilerPath;

    protected override string GenerateCommandLineCommands()
    {
        var builder = new CommandLineBuilder();
        if (RunsOnTheDotNetHost)
        {
            builder.AppendFileNameIfNotNull(CompilerPath);
        }
        return builder.ToString();
    }

    protected override string GenerateResponseFileCommands() => ResponseFile(NoLogo, LoadPatch).ToString();

    // Whoever compiles an edit adds its name and asks for a load patch, which this build may have been unable to make. It reads
    // the first line as nwc's answer. All else is as in the build, or the loaded nwc of one would not serve the other.
    internal string EditArguments() => ResponseFile(noLogo: true, loadPatch: false).ToString();

    private CommandLineBuilder ResponseFile(bool noLogo, bool loadPatch)
    {
        var builder = new CommandLineBuilder(quoteHyphensOnCommandLine: false, useNewLineSeparator: true);
        if (noLogo)
        {
            builder.AppendSwitch("-nologo");
        }
        builder.AppendFileNameIfNotNull(InputAssemblyPath);
        builder.AppendSwitch(PlainCoreModule
            ? "-target:coremodule"
            : CompileAsLibrary ? "-target:library" : "-target:exe");
        builder.AppendSwitchIfNotNull("-platform:", Target);
        builder.AppendSwitchIfNotNull("-optimize:", Optimization);
        builder.AppendSwitchIfNotNull("-out:", CoreModulePath);
        var metadataPaths = MetadataReferences.Select(static item => item.ItemSpec).ToImmutableHashSet(StringComparer.Ordinal);
        var implementationReferences = References.Where(item => !metadataPaths.Contains(item.ItemSpec)).ToArray();
        foreach (var reference in implementationReferences)
        {
            builder.AppendSwitchIfNotNull("-r:", reference.ItemSpec);
        }
        foreach (var reference in MetadataReferences)
        {
            builder.AppendSwitchIfNotNull("-metadatareference:", reference.ItemSpec);
        }
        foreach (var contract in _originalContracts.Read(implementationReferences.Concat(MetadataReferences)))
        {
            builder.AppendSwitchIfNotNull("-originalcontract:", contract);
        }
        // Package provenance, for the diagnostics that name a reference's package: the path, then only the
        // facts the item carries.
        foreach (var origin in _referenceOrigins.Read(implementationReferences, CompilationReferenceRole.Implementation)
            .AddRange(_referenceOrigins.Read(MetadataReferences, CompilationReferenceRole.Metadata)))
        {
            string?[] facts =
            [
                origin.PackageId is null ? null : "package=" + origin.PackageId,
                origin.PackageVersion is null ? null : "version=" + origin.PackageVersion,
                origin.AssetPath is null ? null : "asset=" + origin.AssetPath,
                origin.OriginalReferencePath is null ? null : "original=" + origin.OriginalReferencePath,
            ];
            if (facts.Any(fact => fact is not null))
            {
                builder.AppendSwitchIfNotNull("-referenceorigin:", [origin.Path, .. facts.Where(fact => fact is not null)!], ";");
            }
        }
        foreach (var source in Sources)
        {
            builder.AppendSwitchIfNotNull("-source:", source.ItemSpec);
        }
        builder.AppendSwitchIfNotNull("-runtimelayout:", RuntimeLayoutPath);
        builder.AppendSwitchIfNotNull("-interopmanifest:", InteropManifestPath);
        builder.AppendSwitchIfNotNull("-compilermetadata:", CompilerMetadataPath);
        builder.AppendSwitchIfNotNull("-callbackobject:", NativeCallbackObjectPath);
        AppendIfNotEmpty(builder, "-typesymbols:", TypeSymbolsPath);
        if (EmitStackTrace)
        {
            AppendIfNotEmpty(builder, "-methodsymbols:", MethodSymbolsPath);
        }
        AppendIfNotEmpty(builder, "-typenames:", TypeNames);
        AppendIfNotEmpty(builder, "-gc:", GarbageCollector);
        AppendIfNotEmpty(builder, "-wit:", WitPath);
        AppendIfNotEmpty(builder, "-world:", WitWorld);
        foreach (var module in ImportModules)
        {
            builder.AppendSwitchIfNotNull("-importmodule:", module.ItemSpec);
        }
        foreach (var (name, value) in FoldedFeatureSwitches())
        {
            builder.AppendSwitchIfNotNull("-featureswitch:", $"{name}={(value ? "true" : "false")}");
        }
        foreach (var (name, value) in RuntimeProperties())
        {
            builder.AppendSwitchIfNotNull("-runtimeproperty:", $"{name}={value}");
        }
        foreach (var (library, archive) in LinkedArchives())
        {
            builder.AppendSwitchIfNotNull("-nativearchive:", $"{library}={archive}");
        }
        AppendIfNotEmpty(builder, "-callreplacements:", CallReplacementsPath);
        if (MissingApiAsError)
        {
            builder.AppendSwitch("-missingapierror+");
        }
        if (JavaScriptInteropAsError)
        {
            builder.AppendSwitch("-javascriptinteroperror+");
        }
        if (Barebones)
        {
            builder.AppendSwitch("-barebones+");
        }
        if (ReceiverFlowAudit)
        {
            builder.AppendSwitch("-receiverflowaudit+");
        }
        if (ValueSetAudit)
        {
            builder.AppendSwitch("-valuesetaudit+");
        }
        foreach (var assembly in HotReloadAssemblies)
        {
            builder.AppendSwitchIfNotNull("-hotreloadassembly:", assembly.ItemSpec);
        }
        if (LinkedNativeOnly)
        {
            builder.AppendSwitch("-linkednativeonly+");
            foreach (var library in LinkedLibraryNames())
            {
                builder.AppendSwitchIfNotNull("-nativelibrary:", library);
            }
        }
        AppendIfNotEmpty(builder, "-diagnostictrace:", DiagnosticTracePath);
        AppendIfNotEmpty(builder, "-diagnosticlog:", DiagnosticLogPath);
        AppendIfNotEmpty(builder, "-diagnosticloglevel:", DiagnosticLogLevel);
        if (UseJavaScriptExportBoundary)
        {
            builder.AppendSwitch("-jsexportboundary+");
        }
        if (HostFilesAnswerAtOnce)
        {
            builder.AppendSwitch("-hostfilesatonce+");
        }
        if (HostTakesOutput)
        {
            builder.AppendSwitch("-hosttakesoutput+");
        }
        if (HostGivesSymbols)
        {
            builder.AppendSwitch("-hostgivessymbols+");
        }
        if (StructuredDiagnostics)
        {
            builder.AppendSwitch("-structureddiagnostics+");
        }
        if (bool.TryParse(CompiledUnits, out var compiledUnits))
        {
            builder.AppendSwitch(compiledUnits ? "-compiledunits+" : "-compiledunits-");
        }
        if (VerifyCompiledUnits)
        {
            builder.AppendSwitch("-verifycompiledunits+");
        }
        if (loadPatch)
        {
            builder.AppendSwitch("-loadpatch+");
        }
        if (LoadedCompilerServerPath is { Length: > 0 })
        {
            builder.AppendSwitchIfNotNull("-loadedcompiler:", LoadedCompilerNotePath);
            builder.AppendSwitchIfNotNull("-loadedcompilerserver:", LoadedCompilerServerPath);
        }
        else if (LoadedCompilerEnded)
        {
            builder.AppendSwitchIfNotNull("-loadedcompilerended:", LoadedCompilerNotePath);
        }
        if (EditArgumentsPath is { Length: > 0 })
        {
            builder.AppendSwitchIfNotNull("-editfolder:", Path.GetDirectoryName(Path.GetFullPath(EditArgumentsPath)));
        }
        if (CodeSplitting)
        {
            builder.AppendSwitch("-codesplitting+");
        }
        if (RelaxedSimd)
        {
            builder.AppendSwitch("-relaxedsimd+");
        }
        if (Timings)
        {
            builder.AppendSwitch("-timings+");
        }
        AppendIfNotEmpty(builder, "-projectdirectory:", ProjectDirectory);
        AppendIfNotEmpty(builder, "-pathmap:", PathMap);
        builder.AppendSwitchIfNotNull("-intermediatedirectory:", IntermediateDirectory);
        builder.AppendSwitchIfNotNull("-wasmtoolsnode:", WasmToolsNodePath);
        builder.AppendSwitchIfNotNull("-wasmtoolscommand:", WasmToolsCommandPath);
        builder.AppendSwitchIfNotNull("-wasmtoolsmodule:", WasmToolsModulePath);
        AppendIfNotEmpty(builder, "-wasmtools:", NativeWasmToolsPath);
        // Auto is nwc's own default for each managed optimization.
        foreach (var (name, value) in new[]
                 {
                     ("loopinvariantfieldhoisting", ManagedLoopInvariantFieldHoisting),
                     ("staticdataviewelimination", ManagedStaticDataViewElimination),
                     ("addresstakenvaluepromotion", ManagedAddressTakenValuePromotion),
                     ("methodinlining", ManagedMethodInlining),
                     ("branchprefixduplication", ManagedBranchPrefixDuplication),
                     ("scalarcallpreservation", ManagedScalarCallPreservation),
                     ("arrayboundscheckelimination", ManagedArrayBoundsCheckElimination),
                     ("loopunrolling", ManagedLoopUnrolling),
                     ("constantargumentpropagation", ManagedConstantArgumentPropagation),
                     ("staticarraypopulationelimination", ManagedStaticArrayPopulationElimination),
                     ("constantcallfolding", ManagedConstantCallFolding),
                     ("switchbittests", ManagedSwitchBitTests),
                     ("devirtualization", ManagedDevirtualization),
                     ("allocationelimination", ManagedAllocationElimination),
                     ("looprotation", ManagedLoopRotation),
                     ("arraystorecheckelimination", ManagedArrayStoreCheckElimination),
                     ("dispatcherelimination", ManagedDispatcherElimination),
                     ("emptyfinallyremoval", ManagedEmptyFinallyRemoval),
                     ("structscalarreplacement", ManagedStructScalarReplacement),
                     ("allocationscalarreplacement", ManagedAllocationScalarReplacement),
                     ("idempotentloopcollapse", ManagedIdempotentLoopCollapse),
                     ("loopstoreforwarding", ManagedLoopStoreForwarding),
                     ("arrayloopidioms", ManagedArrayLoopIdioms),
                     ("loopvectorization", ManagedLoopVectorization),
                     ("purecallreuse", ManagedPureCallReuse),
                     ("fieldloadreuse", ManagedFieldLoadReuse),
                     ("conditionalstoremerging", ManagedConditionalStoreMerging),
                     ("inlinearraydata", ManagedInlineArrayData),
                     ("quotientreuse", ManagedQuotientReuse),
                     ("integercheckelimination", ManagedIntegerCheckElimination),
                     ("loopinvariantexpressionhoisting", ManagedLoopInvariantExpressionHoisting),
                     ("multicastinlinedispatch", ManagedMulticastInlineDispatch),
                     ("newobjectnullcheckelimination", ManagedNewObjectNullCheckElimination),
                     ("loopstrengthreduction", ManagedLoopStrengthReduction),
                     ("rangebranchfolding", ManagedRangeBranchFolding),
                     ("unwrittenstaticfieldfolding", ManagedUnwrittenStaticFieldFolding),
                     ("conditionalselects", ManagedConditionalSelects),
                     ("byrefnullcheckelimination", ManagedByRefNullCheckElimination),
                     ("knownargumentspecialization", ManagedKnownArgumentSpecialization),
                     ("deadloopdeletion", ManagedDeadLoopDeletion),
                     ("tailrecursionelimination", ManagedTailRecursionElimination),
                     ("deadvalueelimination", ManagedDeadValueElimination),
                     ("staticpreinitialization", ManagedStaticPreinitialization),
                     ("constantmathfolding", ManagedConstantMathFolding),
                     ("conditionalloopvectorization", ManagedConditionalLoopVectorization),
                     ("untakenbranchelimination", ManagedUntakenBranchElimination),
                 })
        {
            if (value is not ("" or "Auto"))
            {
                builder.AppendSwitchIfNotNull($"-managed{name}:", value);
            }
        }
        if (StartupSnapshot is not ("" or "Auto"))
        {
            builder.AppendSwitchIfNotNull("-startupsnapshot:", StartupSnapshot);
        }
        return builder;
    }

    private static void AppendIfNotEmpty(CommandLineBuilder builder, string option, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            builder.AppendSwitchIfNotNull(option, value);
        }
    }
}
