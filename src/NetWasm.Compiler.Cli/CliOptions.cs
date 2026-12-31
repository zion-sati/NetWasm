// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Cli;

// What nwc builds, as csc's -target: an executable with a managed entry point,
// a library, or a module whose entry is one static method (-entry).
internal enum NwcTarget
{
    Exe,
    Library,
    Function,
    // A library build of a WIT world as a plain core module, without WASI.
    CoreModule,
}

internal sealed record CompileCliOptions(
    string Input,
    string Output,
    NwcTarget Target,
    string EntryType,
    string EntryMethod,
    ImmutableArray<string> References,
    ImmutableArray<RequestedExport> Exports,
    WasmTarget Platform)
{
    // The last value of each name, in name order; a value may hold '=' but not '\0'.
    private static ImmutableArray<(string Name, string Value)> ParseRuntimeProperties(ImmutableArray<string> values)
    {
        var properties = new System.Collections.Generic.SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var value in values)
        {
            var separator = value.IndexOf('=');
            if (separator <= 0 || value.Contains('\0'))
                throw CliOptionException.Create($"-runtimeproperty '{value}' must be name=value");
            properties[value[..separator]] = value[(separator + 1)..];
        }
        return [.. properties.Select(pair => (pair.Key, pair.Value))];
    }

    private static ImmutableArray<(string Library, string Path)> ParseNativeArchives(ImmutableArray<string> values) =>
    [
        .. values.Select(value => value.IndexOf('=') is var separator && separator > 0 && separator < value.Length - 1 &&
            !value.Contains('\0')
                ? (value[..separator], value[(separator + 1)..])
                : throw CliOptionException.Create($"-nativearchive '{value}' must be library=path")),
    ];

    private static ImmutableDictionary<string, bool> ParseFeatureSwitches(ImmutableArray<string> values)
    {
        var switches = ImmutableDictionary.CreateBuilder<string, bool>(StringComparer.Ordinal);
        foreach (var value in values)
        {
            var separator = value.LastIndexOf('=');
            if (separator <= 0 || !bool.TryParse(value[(separator + 1)..], out var enabled))
                throw CliOptionException.Create($"-featureswitch '{value}' must be name=true or name=false");
            switches[value[..separator]] = enabled;
        }
        return switches.ToImmutable();
    }

    public static readonly FrozenSet<string> Names = new[]
    {
        "out", "reference", "r", "metadatareference", "originalcontract", "referenceorigin", "target", "entry", "export", "platform", "optimize", "pathmap", "source", "interopmanifest", "runtimelayout", "compilermetadata",
        "typesymbols", "methodsymbols", "typenames", "gc", "callbackobject", "wit", "world", "importmodule",
        "nativelibrary", "nativearchive", "callreplacements", "linkednativeonly", "missingapierror", "javascriptinteroperror",
        "receiverflowaudit", "valuesetaudit", "hotreloadassembly", "loadpatch", "loadedcompiler", "loadedcompilerserver", "loadedcompilerended", "editfolder", "edit", "featureswitch", "runtimeproperty", "barebones",
        "diagnostictrace", "diagnosticlog", "diagnosticloglevel", "jsexportboundary", "hostfilesatonce", "hosttakesoutput", "hostgivessymbols", "structureddiagnostics",
        "compiledunits", "verifycompiledunits", "codesplitting", "relaxedsimd", "timings",
        "projectdirectory", "intermediatedirectory", "wasmtools", "wasmtoolsnode", "wasmtoolscommand",
        "wasmtoolsmodule", "managedloopinvariantfieldhoisting", "managedstaticdataviewelimination",
        "managedaddresstakenvaluepromotion", "managedmethodinlining", "managedbranchprefixduplication",
        "managedscalarcallpreservation", "managedarrayboundscheckelimination", "managedloopunrolling",
        "managedconstantargumentpropagation", "managedstaticarraypopulationelimination",
        "managedconstantcallfolding", "managedswitchbittests", "manageddevirtualization",
        "managedallocationelimination", "managedlooprotation", "managedarraystorecheckelimination",
        "manageddispatcherelimination", "managedemptyfinallyremoval", "managedstructscalarreplacement", "managedallocationscalarreplacement",
        "managedidempotentloopcollapse", "managedloopstoreforwarding", "managedarrayloopidioms", "managedloopvectorization",
        "managedpurecallreuse", "managedfieldloadreuse", "managedconditionalstoremerging", "managedinlinearraydata",
        "managedquotientreuse", "managedintegercheckelimination", "managedloopinvariantexpressionhoisting",
        "managedmulticastinlinedispatch",
        "managednewobjectnullcheckelimination", "managedloopstrengthreduction", "managedrangebranchfolding",
        "managedunwrittenstaticfieldfolding", "managedconditionalselects", "managedbyrefnullcheckelimination",
        "managedknownargumentspecialization", "manageddeadloopdeletion", "managedtailrecursionelimination",
        "manageddeadvalueelimination", "managedstaticpreinitialization", "managedconstantmathfolding", "startupsnapshot",
        "managedconditionalloopvectorization", "manageduntakenbranchelimination",
        "managedcheckedmode",
    }.ToFrozenSet(StringComparer.Ordinal);

    public FinalWasmOptimization Optimization { get; init; } = FinalWasmOptimization.Oz;
    // Reference facades the compiler reads for metadata and never executes (-metadatareference, a list like -r).
    public ImmutableArray<string> MetadataReferences { get; init; } = [];
    // The original contract images metadata references were generated from (-originalcontract).
    public ImmutableArray<string> OriginalContracts { get; init; } = [];
    // Where a reference came from, for the diagnostics that name its package (-referenceorigin).
    public ImmutableArray<CompilationReferenceOrigin> ReferenceOrigins { get; init; } = [];
    public string? PathMap { get; init; }
    public ImmutableArray<string> Sources { get; init; } = [];
    public string? InteropManifest { get; init; }
    public string? RuntimeLayout { get; init; }
    public string? CompilerMetadata { get; init; }
    public string? TypeSymbols { get; init; }
    public string? MethodSymbols { get; init; }
    // The names the type-symbols sidecar holds, as the SDK's NetWasmTypeNames spells them; ExceptionTypeNamesOnly
    // when -typenames is absent.
    public TypeNameScope TypeNames { get; init; } = TypeNameScope.ExceptionTypeNamesOnly;
    // The collector the program is compiled for; none when -gc is absent.
    public RuntimeCollector? Collector { get; init; }
    public string? CallbackObject { get; init; }
    public string? Wit { get; init; }
    public string? World { get; init; }
    // Modules the input's native archives import from; the host supplies them.
    public ImmutableArray<string> ImportModules { get; init; } = [];
    // The native libraries the program links, by NetWasmLibraryName; with LinkedNativeOnly, a P/Invoke into any
    // other library compiles to a body that throws DllNotFoundException.
    public ImmutableArray<string> NativeLibraries { get; init; } = [];
    public bool LinkedNativeOnly { get; init; }
    // A reached method naming a member its declaring type lacks fails the compile, rather than throwing when called.
    public bool MissingApiError { get; init; }
    // A program no JavaScript host runs fails the compile if it reaches JavaScript interop, rather than throwing when
    // called.
    public bool JavaScriptInteropError { get; init; }
    // -barebones+: a program without exceptions, whose failed checks trap.
    public bool Barebones { get; init; }
    // -receiverflowaudit+: precise dispatch sites check their receivers against the receiver flow analysis's sets.
    public bool ReceiverFlowAudit { get; init; }

    // -valuesetaudit+: code no value was found to run fails where it starts.
    public bool ValueSetAudit { get; init; }
    // -edit:name: compile an edit that no build has made, in the folder of this name in -editfolder.
    public EditFolder? Edit { get; init; }
    // -hotreloadassembly:name: an assembly whose methods a patch may replace in the running program.
    public ImmutableArray<string> HotReloadAssemblies { get; init; } = [];

    // -loadpatch+: the module the last hot-reload build left may stay, with a patch for a program that starts from it.
    public bool LoadPatch { get; init; }
    // -nativearchive:library=path: a native archive the program links, for its library.
    public ImmutableArray<(string Library, string Path)> NativeArchives { get; init; } = [];
    // -callreplacements:path: a list of the program's calls that call another method instead (CallReplacementListReader).
    public string? CallReplacements { get; init; }
    // -featureswitch:name=true|false: a feature switch the compiler folds.
    public ImmutableDictionary<string, bool> FeatureSwitches { get; init; } = ImmutableDictionary<string, bool>.Empty;
    // -runtimeproperty:name=value: a host property AppContext reads, as from runtimeconfig.json.
    public ImmutableArray<(string Name, string Value)> RuntimeProperties { get; init; } = [];
    public string? DiagnosticTrace { get; init; }
    public string? DiagnosticLog { get; init; }
    public LogLevel? DiagnosticLogLevel { get; init; }
    public bool UseJavaScriptExportBoundary { get; init; }
    public bool HostFilesAnswerAtOnce { get; init; }
    public bool HostTakesOutput { get; init; }
    public bool HostGivesSymbols { get; init; }
    public bool StructuredDiagnostics { get; init; }
    // Keep and reuse compiled units in the intermediate directory; on by default.
    // Absent: on at O0 (and no optimization), off at the optimizing levels.
    public bool? CompiledUnits { get; init; }
    public bool VerifyCompiledUnits { get; init; }
    // Cut the code only NetWasm.Splitting.LazyModule.LoadAsync bodies reach into lazily loaded pieces.
    public bool CodeSplitting { get; init; }

    // Lower the vector operations whose results may depend on the hardware to relaxed SIMD.
    public bool RelaxedSimd { get; init; }
    // -timings+: one line with the time each compiler stage took, after the compile.
    public bool Timings { get; init; }
    public string? ProjectDirectory { get; init; }
    public string? IntermediateDirectory { get; init; }
    public ExternalToolCommand? WasmTools { get; init; }
    public string? ManagedLoopInvariantFieldHoisting { get; init; }
    public string? ManagedStaticDataViewElimination { get; init; }
    public string? ManagedAddressTakenValuePromotion { get; init; }
    public string? ManagedMethodInlining { get; init; }
    public string? ManagedBranchPrefixDuplication { get; init; }
    public string? ManagedScalarCallPreservation { get; init; }
    public string? ManagedArrayBoundsCheckElimination { get; init; }
    public string? ManagedLoopUnrolling { get; init; }
    public string? ManagedConstantArgumentPropagation { get; init; }
    public string? ManagedStaticArrayPopulationElimination { get; init; }
    public string? ManagedConstantCallFolding { get; init; }
    public string? ManagedSwitchBitTests { get; init; }
    public string? ManagedDevirtualization { get; init; }
    public string? ManagedAllocationElimination { get; init; }
    public string? ManagedLoopRotation { get; init; }
    public string? ManagedArrayStoreCheckElimination { get; init; }
    public string? ManagedDispatcherElimination { get; init; }
    public string? ManagedEmptyFinallyRemoval { get; init; }
    public string? ManagedStructScalarReplacement { get; init; }
    public string? ManagedAllocationScalarReplacement { get; init; }
    public string? ManagedIdempotentLoopCollapse { get; init; }
    public string? ManagedLoopStoreForwarding { get; init; }
    public string? ManagedArrayLoopIdioms { get; init; }
    public string? ManagedLoopVectorization { get; init; }
    public string? ManagedPureCallReuse { get; init; }
    public string? ManagedFieldLoadReuse { get; init; }
    public string? ManagedConditionalStoreMerging { get; init; }
    public string? ManagedInlineArrayData { get; init; }
    public string? ManagedQuotientReuse { get; init; }
    public string? ManagedIntegerCheckElimination { get; init; }
    public string? ManagedLoopInvariantExpressionHoisting { get; init; }
    public string? ManagedMulticastInlineDispatch { get; init; }
    public string? ManagedNewObjectNullCheckElimination { get; init; }
    public string? ManagedLoopStrengthReduction { get; init; }
    public string? ManagedRangeBranchFolding { get; init; }
    public string? ManagedUnwrittenStaticFieldFolding { get; init; }

    public string? ManagedConditionalSelects { get; init; }

    public string? ManagedByRefNullCheckElimination { get; init; }

    public string? ManagedKnownArgumentSpecialization { get; init; }

    public string? ManagedDeadLoopDeletion { get; init; }
    public string? ManagedTailRecursionElimination { get; init; }
    public string? ManagedDeadValueElimination { get; init; }
    public string? ManagedStaticPreinitialization { get; init; }
    public string? ManagedConstantMathFolding { get; init; }
    public string? ManagedConditionalLoopVectorization { get; init; }
    public string? ManagedUntakenBranchElimination { get; init; }
    public string? ManagedCheckedMode { get; init; }

    public string? StartupSnapshot { get; init; }

    public static CompileCliOptions Parse(NwcArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var input = arguments.Inputs.Length switch
        {
            1 => arguments.Inputs[0],
            0 => throw CliOptionException.Create("no input assembly was specified"),
            _ => throw CliOptionException.Create(
                $"only one input assembly can be compiled: {string.Join(", ", arguments.Inputs)}"),
        };
        var target = arguments.Single("target") switch
        {
            null or "exe" => NwcTarget.Exe,
            "library" => NwcTarget.Library,
            "function" => NwcTarget.Function,
            "coremodule" => NwcTarget.CoreModule,
            _ => throw CliOptionException.Create("-target must be 'exe', 'library', 'function' or 'coremodule'"),
        };
        var entry = arguments.Single("entry");
        (var entryType, var entryMethod) = target == NwcTarget.Function
            ? ParseMethod(entry ?? throw CliOptionException.Create("-target:function requires -entry:Type::Method"))
            : entry is null
                ? (string.Empty, string.Empty)
                : throw CliOptionException.Create("-entry is only valid with -target:function");
        var references = arguments.List("reference", "r");
        var metadataReferences = arguments.List("metadatareference");
        return new(
            input,
            arguments.Single("out") ?? throw CliOptionException.Create("no output file was specified (-out)"),
            target,
            entryType,
            entryMethod,
            references,
            [.. arguments.Many("export").Select(ParseExport)],
            ParsePlatform(arguments.Single("platform")))
        {
            Optimization = ParseOptimization(arguments.Single("optimize")),
            MetadataReferences = metadataReferences,
            OriginalContracts = arguments.Many("originalcontract"),
            ReferenceOrigins = [.. arguments.ManyLists("referenceorigin").Select(entries => ParseReferenceOrigin(entries, references, metadataReferences))],
            PathMap = arguments.Single("pathmap"),
            Sources = arguments.Many("source"),
            InteropManifest = arguments.Single("interopmanifest"),
            RuntimeLayout = arguments.Single("runtimelayout"),
            CompilerMetadata = arguments.Single("compilermetadata"),
            TypeSymbols = arguments.Single("typesymbols"),
            MethodSymbols = arguments.Single("methodsymbols"),
            TypeNames = ParseTypeNames(arguments.Single("typenames")),
            Collector = ParseCollector(arguments.Single("gc")),
            CallbackObject = arguments.Single("callbackobject"),
            Wit = arguments.Single("wit"),
            World = arguments.Single("world"),
            ImportModules = arguments.Many("importmodule"),
            NativeLibraries = arguments.Many("nativelibrary"),
            LinkedNativeOnly = arguments.Toggle("linkednativeonly"),
            MissingApiError = arguments.Toggle("missingapierror"),
            JavaScriptInteropError = arguments.Toggle("javascriptinteroperror"),
            Barebones = arguments.Toggle("barebones"),
            ReceiverFlowAudit = arguments.Toggle("receiverflowaudit"),
            ValueSetAudit = arguments.Toggle("valuesetaudit"),
            HotReloadAssemblies = arguments.Many("hotreloadassembly"),
            LoadPatch = arguments.Toggle("loadpatch"),
            Edit = ParseEdit(arguments.Single("edit"), arguments.Single("editfolder"), arguments.Toggle("loadpatch")),
            NativeArchives = ParseNativeArchives(arguments.Many("nativearchive")),
            CallReplacements = arguments.Single("callreplacements"),
            FeatureSwitches = ParseFeatureSwitches(arguments.Many("featureswitch")),
            RuntimeProperties = ParseRuntimeProperties(arguments.Many("runtimeproperty")),
            DiagnosticTrace = arguments.Single("diagnostictrace"),
            DiagnosticLog = arguments.Single("diagnosticlog"),
            DiagnosticLogLevel = ParseLogLevel(arguments.Single("diagnosticloglevel")),
            UseJavaScriptExportBoundary = arguments.Toggle("jsexportboundary"),
            HostFilesAnswerAtOnce = arguments.Toggle("hostfilesatonce"),
            HostTakesOutput = arguments.Toggle("hosttakesoutput"),
            HostGivesSymbols = arguments.Toggle("hostgivessymbols"),
            StructuredDiagnostics = arguments.Toggle("structureddiagnostics"),
            CompiledUnits = arguments.Toggle("compiledunits", absent: null),
            VerifyCompiledUnits = arguments.Toggle("verifycompiledunits"),
            CodeSplitting = arguments.Toggle("codesplitting"),
            RelaxedSimd = arguments.Toggle("relaxedsimd"),
            Timings = arguments.Toggle("timings"),
            ProjectDirectory = arguments.Single("projectdirectory"),
            IntermediateDirectory = arguments.Single("intermediatedirectory"),
            WasmTools = ParseWasmTools(
                arguments.Single("wasmtools"),
                arguments.Single("wasmtoolsnode"),
                arguments.Single("wasmtoolscommand"),
                arguments.Single("wasmtoolsmodule")),
            ManagedLoopInvariantFieldHoisting = arguments.Single("managedloopinvariantfieldhoisting"),
            ManagedStaticDataViewElimination = arguments.Single("managedstaticdataviewelimination"),
            ManagedAddressTakenValuePromotion = arguments.Single("managedaddresstakenvaluepromotion"),
            ManagedMethodInlining = arguments.Single("managedmethodinlining"),
            ManagedBranchPrefixDuplication = arguments.Single("managedbranchprefixduplication"),
            ManagedScalarCallPreservation = arguments.Single("managedscalarcallpreservation"),
            ManagedArrayBoundsCheckElimination = arguments.Single("managedarrayboundscheckelimination"),
            ManagedLoopUnrolling = arguments.Single("managedloopunrolling"),
            ManagedConstantArgumentPropagation = arguments.Single("managedconstantargumentpropagation"),
            ManagedStaticArrayPopulationElimination = arguments.Single("managedstaticarraypopulationelimination"),
            ManagedConstantCallFolding = arguments.Single("managedconstantcallfolding"),
            ManagedSwitchBitTests = arguments.Single("managedswitchbittests"),
            ManagedDevirtualization = arguments.Single("manageddevirtualization"),
            ManagedAllocationElimination = arguments.Single("managedallocationelimination"),
            ManagedLoopRotation = arguments.Single("managedlooprotation"),
            ManagedArrayStoreCheckElimination = arguments.Single("managedarraystorecheckelimination"),
            ManagedDispatcherElimination = arguments.Single("manageddispatcherelimination"),
            ManagedEmptyFinallyRemoval = arguments.Single("managedemptyfinallyremoval"),
            ManagedStructScalarReplacement = arguments.Single("managedstructscalarreplacement"),
            ManagedAllocationScalarReplacement = arguments.Single("managedallocationscalarreplacement"),
            ManagedIdempotentLoopCollapse = arguments.Single("managedidempotentloopcollapse"),
            ManagedLoopStoreForwarding = arguments.Single("managedloopstoreforwarding"),
            ManagedArrayLoopIdioms = arguments.Single("managedarrayloopidioms"),
            ManagedLoopVectorization = arguments.Single("managedloopvectorization"),
            ManagedPureCallReuse = arguments.Single("managedpurecallreuse"),
            ManagedFieldLoadReuse = arguments.Single("managedfieldloadreuse"),
            ManagedConditionalStoreMerging = arguments.Single("managedconditionalstoremerging"),
            ManagedInlineArrayData = arguments.Single("managedinlinearraydata"),
            ManagedQuotientReuse = arguments.Single("managedquotientreuse"),
            ManagedIntegerCheckElimination = arguments.Single("managedintegercheckelimination"),
            ManagedLoopInvariantExpressionHoisting = arguments.Single("managedloopinvariantexpressionhoisting"),
            ManagedMulticastInlineDispatch = arguments.Single("managedmulticastinlinedispatch"),
            ManagedNewObjectNullCheckElimination = arguments.Single("managednewobjectnullcheckelimination"),
            ManagedLoopStrengthReduction = arguments.Single("managedloopstrengthreduction"),
            ManagedRangeBranchFolding = arguments.Single("managedrangebranchfolding"),
            ManagedUnwrittenStaticFieldFolding = arguments.Single("managedunwrittenstaticfieldfolding"),
            ManagedConditionalSelects = arguments.Single("managedconditionalselects"),
            ManagedByRefNullCheckElimination = arguments.Single("managedbyrefnullcheckelimination"),
            ManagedKnownArgumentSpecialization = arguments.Single("managedknownargumentspecialization"),
            ManagedDeadLoopDeletion = arguments.Single("manageddeadloopdeletion"),
            ManagedTailRecursionElimination = arguments.Single("managedtailrecursionelimination"),
            ManagedDeadValueElimination = arguments.Single("manageddeadvalueelimination"),
            ManagedStaticPreinitialization = arguments.Single("managedstaticpreinitialization"),
            ManagedConstantMathFolding = arguments.Single("managedconstantmathfolding"),
            StartupSnapshot = arguments.Single("startupsnapshot"),
            ManagedConditionalLoopVectorization = arguments.Single("managedconditionalloopvectorization"),
            ManagedUntakenBranchElimination = arguments.Single("manageduntakenbranchelimination"),
            ManagedCheckedMode = arguments.Single("managedcheckedmode"),
        };
    }

    // The name comes from another process, and must not lead out of the folder.
    private static EditFolder? ParseEdit(string? name, string? folder, bool loadPatch) => (name, folder) switch
    {
        (null, _) => null,
        ({ Length: EditFolder.NameLength }, { } parent) when loadPatch && name.All(char.IsAsciiHexDigitLower) => new(parent, name),
        ({ Length: EditFolder.NameLength }, _) when name.All(char.IsAsciiHexDigitLower) =>
            throw CliOptionException.Create("-edit needs -editfolder and -loadpatch+"),
        _ => throw CliOptionException.Create($"-edit must be {EditFolder.NameLength} hexadecimal digits in lower case"),
    };

    // wasm-tools runs as the toolchain's JavaScript build under node, or as the native
    // build of the same release that -wasmtools names; without either, nwc runs the
    // wasm-tools on the PATH.
    private static ExternalToolCommand? ParseWasmTools(string? native, string? node, string? command, string? module) =>
        (node, command, module) switch
        {
            (null, null, null) => native is null ? null : new(native, []),
            ({ } executable, { } script, { } component) =>
                ExternalToolCommand.ForWasmTools(executable, script, component, native),
            _ => throw CliOptionException.Create(
                "-wasmtoolsnode, -wasmtoolscommand and -wasmtoolsmodule must be given together"),
        };

    // -referenceorigin:<file>;package=<id>;version=<version>;asset=<path>;original=<file>: the file names a
    // reference or metadata reference, which decides its role; the facts after it are optional.
    private static CompilationReferenceOrigin ParseReferenceOrigin(
        ImmutableArray<string> entries,
        ImmutableArray<string> references,
        ImmutableArray<string> metadataReferences)
    {
        if (entries.Length == 0)
        {
            throw CliOptionException.Create("-referenceorigin must start with a reference file");
        }
        var path = entries[0];
        var role = metadataReferences.Contains(path) ? CompilationReferenceRole.Metadata
            : references.Contains(path) ? CompilationReferenceRole.Implementation
            : throw CliOptionException.Create($"-referenceorigin names '{path}', which is not a -reference or -metadatareference");
        string? package = null, version = null, asset = null, original = null;
        foreach (var fact in entries.Skip(1))
        {
            var separator = fact.IndexOf('=', StringComparison.Ordinal);
            var value = separator < 0 ? null : fact[(separator + 1)..];
            switch (separator < 0 ? fact : fact[..separator])
            {
                case "package": package = value; break;
                case "version": version = value; break;
                case "asset": asset = value; break;
                case "original": original = value; break;
                default:
                    throw CliOptionException.Create(
                        $"-referenceorigin facts are package=, version=, asset= and original=, not '{fact}'");
            }
        }
        return new CompilationReferenceOrigin(path, role, package, version, asset, original);
    }

    private static RequestedExport ParseExport(string value)
    {
        var separator = value.IndexOf('=', StringComparison.Ordinal);
        if (separator <= 0 || separator == value.Length - 1)
        {
            throw CliOptionException.Create("-export must use 'name=Namespace.Type::Method' syntax");
        }
        var (type, method) = ParseMethod(value[(separator + 1)..]);
        return new RequestedExport(value[..separator], type, method);
    }

    private static (string Type, string Method) ParseMethod(string value)
    {
        var parts = value.Split("::", 2, StringSplitOptions.None);
        return parts.Length == 2 && parts[0].Length != 0 && parts[1].Length != 0
            ? (parts[0], parts[1])
            : throw CliOptionException.Create("a method must use 'Namespace.Type::Method' syntax");
    }

    internal static WasmTarget ParsePlatform(string? value) => value switch
    {
        null or "wasm32" => WasmTarget.Wasm32,
        "wasm64" => WasmTarget.Wasm64,
        _ => throw CliOptionException.Create("-platform must be 'wasm32' or 'wasm64'"),
    };

    // The levels by NetWasm.Extensions.Logging's names, exactly as spelled there.
    private static readonly ImmutableArray<LogLevel> LogLevels =
        [LogLevel.Trace, LogLevel.Debug, LogLevel.Information, LogLevel.Warning, LogLevel.Error, LogLevel.Critical];

    internal static LogLevel? ParseLogLevel(string? value)
    {
        if (value is null) return null;
        foreach (var level in LogLevels)
        {
            if (string.Equals(level.ToString(), value, StringComparison.Ordinal)) return level;
        }
        throw CliOptionException.Create(
            "-diagnosticloglevel must be " + string.Join(", ", LogLevels.Take(LogLevels.Length - 1).Select(Quoted)) +
            " or " + Quoted(LogLevels[^1]));
    }

    private static string Quoted(LogLevel level) => $"'{level}'";

    // The names are the runtime's, exactly as NetWasmGarbageCollector spells them.
    internal static RuntimeCollector? ParseCollector(string? value) => value is null
        ? null
        : RuntimeCollector.Named(value) ?? throw CliOptionException.Create(
            "-gc must be " + string.Join(", ", RuntimeCollector.All.Take(RuntimeCollector.All.Length - 1)
                .Select(collector => $"'{collector.Name}'")) + $" or '{RuntimeCollector.All[^1].Name}'");

    internal static TypeNameScope ParseTypeNames(string? value) => value switch
    {
        null or "ExceptionTypeNamesOnly" => TypeNameScope.ExceptionTypeNamesOnly,
        "Full" => TypeNameScope.Full,
        "None" => TypeNameScope.None,
        _ => throw CliOptionException.Create("-typenames must be 'Full', 'ExceptionTypeNamesOnly' or 'None'"),
    };

    internal static FinalWasmOptimization ParseOptimization(string? value) => value switch
    {
        null or "Oz" => FinalWasmOptimization.Oz,
        "None" or "none" => FinalWasmOptimization.None,
        "O0" => FinalWasmOptimization.O0,
        "O1" => FinalWasmOptimization.O1,
        "O2" => FinalWasmOptimization.O2,
        "O3" => FinalWasmOptimization.O3,
        "Os" => FinalWasmOptimization.Os,
        _ => throw CliOptionException.Create(
            "-optimize must be 'None', 'O0', 'O1', 'O2', 'O3', 'Os' or 'Oz'"),
    };
}

internal sealed record ComponentizeCliOptions(
    string CoreModule,
    string? RuntimeModule,
    string Wit,
    string? World,
    string Output,
    string? Manifest,
    WasmTarget Platform,
    string? InteropManifest,
    string? JcoVersion,
    string? Preview3ShimVersion,
    FinalWasmOptimization Optimization)
{
    public const string CommandName = "componentize";

    public static readonly FrozenSet<string> Names = new[]
    {
        "coremodule", "runtimemodule", "wit", "world", "out", "manifest", "platform",
        "interopmanifest", "jcoversion", "preview3shimversion", "optimize", "managedinlininghints",
        "converge", "entryassembly", "plaincoremodule", "lowmemoryunused", "mergesimilarfunctions", "relaxedsimd",
    }.ToFrozenSet(StringComparer.Ordinal);

    public string? ManagedInliningHints { get; init; }

    // A command's assembly, whose Main decides how the component lifts wasi:cli/run; a library
    // component has none.
    public string? EntryAssembly { get; init; }

    public bool Converge { get; init; }

    // Whether functions that differ only in constants and call targets share one body; null leaves the choice to the
    // optimization preset.
    public bool? MergeSimilarFunctions { get; init; }
    public bool RelaxedSimd { get; init; }

    // Write the linked core module itself, a plain core module without WASI, instead of a
    // component; it has no component manifest.
    public bool PlainCoreModule { get; init; }
    // Null leaves the choice to the optimization preset.
    public bool? LowMemoryUnused { get; init; }

    public static ComponentizeCliOptions Parse(NwcArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Inputs.Length != 0)
        {
            throw CliOptionException.Create(
                $"componentize takes no input files: {string.Join(", ", arguments.Inputs)}");
        }
        var plainCoreModule = arguments.Toggle("plaincoremodule");
        return new(
            arguments.Single("coremodule") ?? throw CliOptionException.Create("no core module was specified (-coremodule)"),
            arguments.Single("runtimemodule"),
            arguments.Single("wit") ?? throw CliOptionException.Create("no WIT package was specified (-wit)"),
            arguments.Single("world"),
            arguments.Single("out") ?? throw CliOptionException.Create("no output file was specified (-out)"),
            arguments.Single("manifest") ?? (plainCoreModule
                ? null
                : throw CliOptionException.Create("no manifest file was specified (-manifest)")),
            CompileCliOptions.ParsePlatform(arguments.Single("platform")),
            arguments.Single("interopmanifest"),
            arguments.Single("jcoversion"),
            arguments.Single("preview3shimversion"),
            CompileCliOptions.ParseOptimization(arguments.Single("optimize")))
        {
            ManagedInliningHints = arguments.Single("managedinlininghints"),
            Converge = arguments.Toggle("converge"),
            MergeSimilarFunctions = arguments.Toggle("mergesimilarfunctions", absent: null),
            RelaxedSimd = arguments.Toggle("relaxedsimd"),
            EntryAssembly = arguments.Single("entryassembly"),
            PlainCoreModule = plainCoreModule,
            LowMemoryUnused = arguments.Toggle("lowmemoryunused", absent: null),
        };
    }
}

// Reads the options of one command: each value option at most once, a list
// option any number of times, a flag without a value, and a toggle as -name,
// -name+ or -name-.
internal static class NwcOptionValues
{
    public static string? Single(this NwcArguments arguments, string name)
    {
        var options = Named(arguments, name).ToArray();
        return options.Length switch
        {
            0 => null,
            1 => Value(options[0]),
            _ => throw CliOptionException.Create($"option '-{name}' was specified more than once"),
        };
    }

    public static ImmutableArray<string> Many(this NwcArguments arguments, string name) =>
        [.. Named(arguments, name).Select(Value)];

    // Each occurrence of an option as its own list, split as List splits one.
    public static ImmutableArray<ImmutableArray<string>> ManyLists(this NwcArguments arguments, string name) =>
        [.. Named(arguments, name).Select(option => NwcQuotedText.SplitList(RequireValue(option)).ToImmutableArray())];

    // A reference list, as csc reads one: several per option, separated by ',' or
    // ';' outside quotes, in command-line order whichever of the names each
    // option uses.
    public static ImmutableArray<string> List(this NwcArguments arguments, params string[] names) =>
    [
        .. arguments.Options.Where(option => names.Contains(option.Name))
            .SelectMany(option => NwcQuotedText.SplitList(RequireValue(option))),
    ];

    public static bool Flag(this NwcArguments arguments, string name)
    {
        var options = Named(arguments, name).ToArray();
        foreach (var option in options)
        {
            if (option.Value is not null)
            {
                throw CliOptionException.Create($"option '{option.Spelling}' takes no value");
            }
        }
        return options.Length != 0;
    }

    public static bool Toggle(this NwcArguments arguments, string name, bool absent = false) =>
        arguments.Toggle(name, (bool?)absent) ?? absent;

    public static bool? Toggle(this NwcArguments arguments, string name, bool? absent) => Named(arguments, name).LastOrDefault() switch
    {
        null => absent,
        { Value: null or "+" } => true,
        { Value: "-" } => false,
        var option => throw CliOptionException.Create($"option '{option.Spelling}' takes '+' or '-', not a value"),
    };

    private static IEnumerable<NwcOption> Named(NwcArguments arguments, string name) =>
        arguments.Options.Where(option => option.Name == name);

    private static string Value(NwcOption option) => NwcQuotedText.Unquote(RequireValue(option)) is { Length: > 0 } value
        ? value
        : throw RequiresAValue(option);

    // The value an option was written with, quotes included.
    private static string RequireValue(NwcOption option) => option.Value is { Length: > 0 } value && value is not ("+" or "-")
        ? value
        : throw RequiresAValue(option);

    private static CompilerException RequiresAValue(NwcOption option) =>
        CliOptionException.Create($"option '{option.Spelling}' requires a value");
}
