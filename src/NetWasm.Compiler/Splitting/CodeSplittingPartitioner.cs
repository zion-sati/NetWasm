// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Splitting;

/// <summary>A piece's methods: by definition, and generic instances by canonical name.</summary>
internal sealed record CodeSplittingPiecePlan(
    string Name,
    ImmutableArray<EntityKey> Roots,
    ImmutableHashSet<EntityKey> Methods,
    ImmutableHashSet<string> ConstructedMethods);

internal sealed record CodeSplittingPartition(ImmutableArray<CodeSplittingPiecePlan> Pieces, EntityKey? NotLoaded)
{
    public static CodeSplittingPartition Empty { get; } = new([], null);
}

internal interface ICodeSplittingPartitioner
{
    CodeSplittingPartition Partition(
        MetadataCompilationSnapshot metadata, CompilationPreparation preparation, ReachableProgram program);
}

/// <summary>
/// Decides which methods move into which lazily loaded piece (docs/code-splitting.md). Each
/// <c>LazyModule.LoadAsync("name", () => ...)</c> call names a piece and the lambda that is its root. The program is
/// compiled once, as one closed world; then, for each piece, the program is analyzed again with that piece's lambdas
/// replaced by a throw: what that analysis reaches can run before the piece loads. A method the whole program reaches
/// that the analysis without piece P does not, and that every other piece's analysis does, runs only once P has loaded,
/// so it moves to P. Everything else stays in the main module: what two pieces share, what runs before any piece, and
/// what the program's roots (exports, the entry point, module initializers, code the runtime or host calls) are.
/// </summary>
internal sealed class CodeSplittingPartitioner(
    ICompilationAnalysisBuilder analysis,
    IMethodBodyReaderFactory bodies,
    IMethodInstanceResolverFactory methodInstances,
    ISymbolFormatterFactory symbols,
    IIncomingBranchesFactory incomingBranches,
    ILogger<CodeSplittingPartitioner> logger) : ICodeSplittingPartitioner
{
    public const string FeatureSwitch = "NetWasm.Splitting.IsSupported";
    private const string Namespace = "NetWasm.Splitting";

    private const string LoadAsyncName = "NetWasm.Splitting.LazyModule.LoadAsync";
    private const string ForwarderAttribute = "LazyLoadForwarderAttribute";

    private static readonly Action<ILogger, string, string, string, Exception?> LogNotSplit =
        LoggerMessage.Define<string, string, string>(
            LogLevel.Warning,
            new EventId((int)DiagnosticCode.CodeSplitting, "NW1022"),
            "{Method} calls {Callee} in a way code splitting cannot cut: {Reason} " +
            "The call runs its body from the main module. Pass a constant piece name and a lambda written at the call.");

    private static readonly Action<ILogger, string, string, Exception?> LogBadForwarder =
        LoggerMessage.Define<string, string>(
            LogLevel.Warning,
            new EventId((int)DiagnosticCode.CodeSplitting, "NW1022"),
            "{Method} is marked [LazyLoadForwarder], but {Reason} Calls to it are not split.");

    private static readonly Action<ILogger, string, Exception?> LogEmptyPiece =
        LoggerMessage.Define<string>(
            LogLevel.Warning,
            new EventId((int)DiagnosticCode.CodeSplitting, "NW1022"),
            "Lazily loaded piece '{Piece}' is empty: the main module or another piece reaches all of its code, so it " +
            "stays in the main module.");

    public CodeSplittingPartition Partition(
        MetadataCompilationSnapshot metadata, CompilationPreparation preparation, ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(program);
        var methods = metadata.Methods.ToDictionary(method => method.Key);
        var lazyModule = FindType(metadata, "LazyModule");
        var lazyHost = FindType(metadata, "LazyModuleHost");
        if (lazyModule is null || lazyHost is null) return CodeSplittingPartition.Empty;
        var loads = lazyModule.Methods.Where(key => methods.TryGetValue(key, out var method) && method.Name == "LoadAsync")
            .ToHashSet();
        var library = lazyModule.Methods.Concat(lazyHost.Methods).ToHashSet();
        var notLoaded = lazyHost.Methods.FirstOrDefault(key => methods[key].Name == "ThrowNotLoaded");
        var unknown = lazyHost.Methods.FirstOrDefault(key => methods[key].Name == "Unknown");
        var formatter = symbols.Create(metadata);

        // The calls, in each reached method's IL as written.
        var reader = bodies.Create(metadata);
        var assemblies = metadata.Assemblies.ToDictionary(assembly => assembly.Identity);
        string? FieldName(CilOperand operand) => operand switch
        {
            CilOperand.FieldInstance field => field.Value.Definition.Name,
            CilOperand.Entity entity when assemblies.TryGetValue(entity.Key.Assembly, out var assembly) &&
                assembly.Fields.TryGetValue(entity.Key.MetadataToken, out var field) => field.Name,
            _ => null,
        };
        // Each reached method once, as one of the instances the compile read it as (its body's calls name the same
        // definitions in every instance), in a stable order.
        var reached = program.Methods.Values
            .Concat(program.ConstructedMethods.Values)
            .Select(body => body.Method)
            .Where(method => !library.Contains(method.Definition.Key))
            .GroupBy(method => method.Definition.Key)
            .Select(group => group.MinBy(method => method.CanonicalName, StringComparer.Ordinal)!)
            .OrderBy(method => method.Definition.Key.Assembly.ToString(), StringComparer.Ordinal)
            .ThenBy(method => method.Definition.Key.MetadataToken);
        // Methods marked [LazyLoadForwarder] split as LoadAsync does: how many arguments follow the body, or null.
        var forwarders = new Dictionary<EntityKey, int?>();
        int? Forwarder(EntityKey key)
        {
            if (forwarders.TryGetValue(key, out var known)) return known;
            int? trailing = null;
            if (methods.TryGetValue(key, out var method) && assemblies.TryGetValue(key.Assembly, out var assembly))
            {
                switch (ReadForwarder(assembly.Reader, key.MetadataToken, method.Signature.ParameterTypes.Length))
                {
                    case (int arguments, null):
                        trailing = arguments;
                        break;
                    case (_, string reason):
                        if (logger.IsEnabled(LogLevel.Warning)) LogBadForwarder(logger, formatter.Format(method), reason, null);
                        break;
                }
            }
            forwarders.Add(key, trailing);
            return trailing;
        }

        var roots = new SortedDictionary<string, SortedSet<EntityKey>>(StringComparer.Ordinal);
        foreach (var instance in reached)
        {
            // The compile read this body already, so a failure to read it again is the compiler's.
            var method = instance.Definition;
            var body = reader.ReadMethodBody(instance);
            if (body.Instructions.IsDefaultOrEmpty) continue;
            IIncomingBranches? branches = null;
            for (var index = 0; index < body.Instructions.Length; index++)
            {
                var instruction = body.Instructions[index];
                if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
                    Target(instruction.Operand) is not { } target)
                {
                    continue;
                }
                int trailing;
                if (loads.Contains(target)) trailing = 0;
                else if (Forwarder(target) is { } arguments) trailing = arguments;
                else continue;
                branches ??= incomingBranches.Create(body.Instructions);
                switch (Match(body.Instructions, branches, index, methods, FieldName, trailing))
                {
                    case (string piece, EntityKey lambda, null):
                        if (!roots.TryGetValue(piece, out var set)) roots.Add(piece, set = new(KeyComparer.Instance));
                        set.Add(lambda);
                        break;
                    case (_, _, string reason):
                        if (logger.IsEnabled(LogLevel.Warning))
                        {
                            var callee = loads.Contains(target) ? LoadAsyncName : formatter.Format(methods[target]);
                            LogNotSplit(logger, formatter.Format(method), callee, reason, null);
                        }
                        break;
                }
            }
        }
        if (roots.Count == 0) return new CodeSplittingPartition([], notLoaded == default ? null : notLoaded);

        var allRoots = roots.Values.SelectMany(set => set).ToHashSet();
        if (unknown == default || notLoaded == default)
        {
            throw Invariant("the core library's NetWasm.Splitting.LazyModuleHost lacks " +
                (unknown == default ? "Unknown" : "ThrowNotLoaded") + ", which a split build needs.");
        }
        var unknownInstance = methodInstances.Create(metadata).ResolveMethodInstance(
            unknown.Assembly, unknown.MetadataToken, formatter.Format(methods[unknown]), 0);
        // What runs before each piece loads: the compile's own analysis of the same program with that piece's bodies
        // stubbed out, so a failure only it meets is the compiler's, not the program's. It is held to the whole
        // program's fact answers: the main module is compiled with those, so code they keep runs before the piece loads.
        var before = new Dictionary<string, (HashSet<EntityKey> Methods, HashSet<string> Constructed)>(StringComparer.Ordinal);
        foreach (var (piece, lambdas) in roots)
        {
            ReachableProgram without;
            try
            {
                without = analysis.Analyze(metadata, preparation,
                    new CodeSplittingStubs(lambdas.ToHashSet(), unknownInstance) { HeldFacts = program.Facts }).Program;
            }
            catch (CompilerException exception)
            {
                throw Invariant($"lazily loaded piece '{piece}' could not be analyzed on its own: " +
                    exception.Diagnostic.Message, exception);
            }
            before[piece] = ([.. without.Methods.Keys], [.. without.ConstructedMethods.Keys]);
        }

        // The program's own roots stay where the host and the runtime find them.
        var pinned = new HashSet<EntityKey>(library);
        foreach (var export in program.Exports) pinned.Add(export.Method);
        if (program.EntryPoint is { } entry) pinned.Add(entry.Key);
        foreach (var initializer in program.ModuleInitializers) pinned.Add(initializer);
        foreach (var callback in program.NativeCallbacks.Values) pinned.Add(callback.Definition.Key);
        foreach (var callback in program.HostCallbacks) { pinned.Add(callback.ImportMethod); pinned.Add(callback.Invoke.Definition.Key); }
        bool Pinned(MethodInstanceModel method) =>
            pinned.Contains(method.Definition.Key) || program.GeneratedCallees.Contains(method.CanonicalName);

        var pieces = roots.Keys.ToArray();
        string? Owner(EntityKey definition, bool constructed, string name)
        {
            foreach (var (piece, lambdas) in roots)
            {
                if (lambdas.Contains(definition))
                    return allRoots.Contains(definition) && roots.Count(other => other.Value.Contains(definition)) == 1 ? piece : null;
            }
            string? owner = null;
            foreach (var piece in pieces)
            {
                var reachedBefore = before[piece];
                var runsBefore = constructed ? reachedBefore.Constructed.Contains(name) : reachedBefore.Methods.Contains(definition);
                if (runsBefore) continue;
                // Needed by two pieces together: it stays in the main module.
                if (owner is not null) return null;
                owner = piece;
            }
            return owner;
        }

        var direct = pieces.ToDictionary(piece => piece, _ => ImmutableHashSet.CreateBuilder<EntityKey>(), StringComparer.Ordinal);
        var instances = pieces.ToDictionary(piece => piece, _ => ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        foreach (var (key, body) in program.Methods)
        {
            if (!Pinned(body.Method) && Owner(key, false, body.Method.CanonicalName) is { } owner) direct[owner].Add(key);
        }
        foreach (var (name, body) in program.ConstructedMethods)
        {
            if (!Pinned(body.Method) && Owner(body.Method.Definition.Key, true, name) is { } owner) instances[owner].Add(name);
        }
        var plans = ImmutableArray.CreateBuilder<CodeSplittingPiecePlan>();
        foreach (var piece in pieces)
        {
            if (direct[piece].Count + instances[piece].Count == 0)
            {
                if (logger.IsEnabled(LogLevel.Warning)) LogEmptyPiece(logger, piece, null);
            }
            plans.Add(new(piece, [.. roots[piece]], direct[piece].ToImmutable(), instances[piece].ToImmutable()));
        }
        return new CodeSplittingPartition(plans.ToImmutable(), notLoaded);
    }

    private static CompilerException Invariant(string message, Exception? inner = null) =>
        new(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant, "code splitting: " + message), inner);

    private static TypeDefinitionModel? FindType(MetadataCompilationSnapshot metadata, string name) =>
        metadata.Types.FirstOrDefault(type => type.Namespace == Namespace && type.Name == name);

    private static EntityKey? Target(CilOperand operand) => operand switch
    {
        CilOperand.Entity entity => entity.Key,
        CilOperand.MethodInstance instance => instance.Value.Definition.Key,
        _ => null,
    };

    // A LoadAsync call's piece name and lambda, as C# writes `LoadAsync("name", () => ...)`: the name's ldstr, the
    // lambda's closure (none, a cached static lambda's guard, or a closure object), its ldftn and the delegate's newobj
    // (and the cache store) before the call. A forwarder's call ([LazyLoadForwarder]) has `trailing` arguments after
    // the body, which are skipped first. A call that passes on a body it did not make, with a name that is not a
    // constant, is a library handing on what a forwarder took: no piece and no reason, so nothing to report. The work
    // is the length of the call's arguments: `branches` answers each range check in the range's length.
    internal static (string? Piece, EntityKey Lambda, string? Reason) Match(
        ImmutableArray<CilInstruction> instructions, IIncomingBranches branches, int call,
        IReadOnlyDictionary<EntityKey, MethodDefinitionModel> methods, Func<CilOperand, string?> fieldName,
        int trailing = 0)
    {
        var end = RuntimeAsyncCallStart(instructions, call - 1, methods);
        if (BeforeArguments(instructions, branches, end, trailing, methods) is not { } bodyEnd)
            return (null, default, "an argument after its body is not a simple value (use a local for it).");
        var at = bodyEnd;
        var constructed = 0;
        var stored = false;
        while (at >= 0 && instructions[at].Operation is CilOperation.NewObject or CilOperation.Duplicate or
                   CilOperation.StoreStaticField or CilOperation.Nop)
        {
            // A store into a field other than C#'s cache of a static lambda (<>9__0_0) keeps the delegate where the
            // program can call it without LoadAsync, before the piece loads (`LoadAsync("p", s_saved = () => ...)`).
            if (instructions[at].Operation == CilOperation.StoreStaticField &&
                fieldName(instructions[at].Operand)?.StartsWith("<>9__", StringComparison.Ordinal) != true)
            {
                stored = true;
            }
            if (instructions[at].Operation == CilOperation.NewObject) constructed++;
            at--;
        }
        if (constructed == 0 && BeforeArguments(instructions, branches, bodyEnd, 1, methods) is { } beforeBody &&
            (beforeBody < 0 || instructions[beforeBody].Operation != CilOperation.LoadString))
        {
            return (null, default, null);
        }
        if (at < 0 || instructions[at].Operation != CilOperation.LoadFunction || constructed != 1)
            return (null, default, "its body is not a delegate made at the call.");
        if (Target(instructions[at].Operand) is not { } lambda || !methods.TryGetValue(lambda, out var target) ||
            !IsLambda(target.Name))
        {
            return (null, default, "its body is not a lambda (a method group or local function can run elsewhere too).");
        }
        if (stored) return (null, default, "its body's delegate is also stored in a field, so it can run without the piece.");
        // The piece name is the whole argument right before the body: one ldstr. A branch from outside into the code
        // between it and the call can bring another name (a conditional's other arm).
        if (BodyStart(instructions, branches, at, methods) is not { } bodyStart ||
            LoadedString(instructions, bodyStart - 1) is not { } piece ||
            branches.EnteredFromOutside(bodyStart - 1, call))
        {
            return (null, default, "its piece name is not a constant string.");
        }
        return IsPieceName(piece)
            ? (piece, lambda, null)
            : (null, default, $"its piece name '{piece}' is not 1 to 64 lowercase letters, digits and hyphens " +
                "starting with a letter or digit.");
    }

    // The string an ldstr at `at` loads, or null when no ldstr is there.
    private static string? LoadedString(ImmutableArray<CilInstruction> instructions, int at) =>
        at >= 0 && instructions[at].Operation == CilOperation.LoadString &&
        instructions[at].Operand is CilOperand.UserString { Value: var value }
            ? value
            : null;

    // The first instruction of the body argument whose delegate the ldftn at `loadFunction` makes: a cached static
    // lambda's guard (ldsfld <>9__, dup, brtrue, pop, ldsfld <>9, then the ldftn), or else the one value the delegate
    // closes over (a closure object, `this` or null). Null when neither is there.
    private static int? BodyStart(ImmutableArray<CilInstruction> instructions, IIncomingBranches branches,
        int loadFunction, IReadOnlyDictionary<EntityKey, MethodDefinitionModel> methods)
    {
        if (loadFunction >= 5 &&
            instructions[loadFunction - 1].Operation == CilOperation.LoadStaticField &&
            instructions[loadFunction - 2].Operation == CilOperation.Pop &&
            instructions[loadFunction - 3].Operation == CilOperation.BranchIfTrue &&
            instructions[loadFunction - 4].Operation == CilOperation.Duplicate &&
            instructions[loadFunction - 5].Operation == CilOperation.LoadStaticField)
        {
            return loadFunction - 5;
        }
        return BeforeArguments(instructions, branches, loadFunction - 1, 1, methods) is { } before ? before + 1 : null;
    }

    // A method's [LazyLoadForwarder(pieceParameter, bodyParameter)]: how many parameters follow the body, or why the
    // attribute cannot be used; neither when the method has none. The attribute is found by name, as a library compiled
    // against the core library's reference assembly refers to it.
    internal static (int? Trailing, string? Reason) ReadForwarder(MetadataReader reader, int token, int parameterCount)
    {
        var handle = MetadataTokens.EntityHandle(token);
        if (handle.Kind != HandleKind.MethodDefinition ||
            MetadataTokens.GetRowNumber(handle) > reader.GetTableRowCount(TableIndex.MethodDef))
        {
            return (null, null);
        }
        var definition = reader.GetMethodDefinition((MethodDefinitionHandle)handle);
        foreach (var attributeHandle in definition.GetCustomAttributes())
        {
            var attribute = reader.GetCustomAttribute(attributeHandle);
            EntityHandle type = attribute.Constructor.Kind == HandleKind.MethodDefinition
                ? reader.GetMethodDefinition((MethodDefinitionHandle)attribute.Constructor).GetDeclaringType()
                : reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent;
            var (space, name) = type.Kind switch
            {
                HandleKind.TypeDefinition => (reader.GetTypeDefinition((TypeDefinitionHandle)type).Namespace,
                    reader.GetTypeDefinition((TypeDefinitionHandle)type).Name),
                HandleKind.TypeReference => (reader.GetTypeReference((TypeReferenceHandle)type).Namespace,
                    reader.GetTypeReference((TypeReferenceHandle)type).Name),
                _ => (default(StringHandle), default(StringHandle)),
            };
            if (name.IsNil || reader.GetString(name) != ForwarderAttribute || reader.GetString(space) != Namespace) continue;
            string? pieceName, bodyName;
            try
            {
                var value = reader.GetBlobReader(attribute.Value);
                if (value.ReadUInt16() != 1) return (null, "its attribute could not be read.");
                pieceName = value.ReadSerializedString();
                bodyName = value.ReadSerializedString();
            }
            catch (BadImageFormatException)
            {
                return (null, "its attribute could not be read.");
            }
            int? piece = null, body = null;
            foreach (var parameterHandle in definition.GetParameters())
            {
                var parameter = reader.GetParameter(parameterHandle);
                if (parameter.SequenceNumber == 0) continue;
                var parameterName = reader.GetString(parameter.Name);
                if (parameterName == pieceName) piece = parameter.SequenceNumber;
                if (parameterName == bodyName) body = parameter.SequenceNumber;
            }
            if (piece is null || body is null)
                return (null, $"it has no parameter named '{(piece is null ? pieceName : bodyName)}'.");
            if (body != piece + 1)
                return (null, $"its body parameter '{bodyName}' does not come right after its piece parameter '{pieceName}'.");
            return (parameterCount - body.Value, null);
        }
        return (null, null);
    }

    // The index of the last instruction before the `count` whole argument expressions that end at `end`. Each is read
    // back by what its instructions take from and leave on the stack: a proper tail of one expression leaves fewer
    // values than it takes, so the first point where the tail has left `count` values is where they begin. Null when an
    // instruction's effect is not known here (a branch, say) or a branch from outside lands inside them.
    internal static int? BeforeArguments(ImmutableArray<CilInstruction> instructions, IIncomingBranches branches,
        int end, int count, IReadOnlyDictionary<EntityKey, MethodDefinitionModel> methods)
    {
        if (count == 0) return end;
        var left = 0;
        for (var at = end; at >= 0; at--)
        {
            if (StackEffect(instructions[at], methods) is not { } effect) return null;
            left += effect.Pushes - effect.Pops;
            if (left == count) return branches.EnteredFromOutside(at, end) ? null : at - 1;
        }
        return null;
    }

    // What a straight-line instruction takes from and leaves on the stack, for the kinds an argument is made of.
    private static (int Pops, int Pushes)? StackEffect(CilInstruction instruction,
        IReadOnlyDictionary<EntityKey, MethodDefinitionModel> methods)
    {
        switch (instruction.Operation)
        {
            case CilOperation.Nop or CilOperation.Constrained or CilOperation.Readonly or CilOperation.Volatile or
                CilOperation.Unaligned:
                return (0, 0);
            case CilOperation.LoadArgument or CilOperation.LoadArgumentAddress or CilOperation.LoadLocal or
                CilOperation.LoadLocalAddress or CilOperation.LoadInt32 or CilOperation.LoadInt64 or
                CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadNull or CilOperation.LoadString or
                CilOperation.LoadTypeToken or CilOperation.LoadFieldToken or CilOperation.LoadMethodToken or
                CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress or CilOperation.LoadFunction or
                CilOperation.SizeOf:
                return (0, 1);
            case CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.LoadObject or CilOperation.Box or
                CilOperation.Unbox or CilOperation.UnboxAny or CilOperation.CastClass or CilOperation.IsInstance or
                CilOperation.Negate or CilOperation.OnesComplement or CilOperation.ConvertInt32 or
                CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or CilOperation.ConvertInt64Unsigned or
                CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or CilOperation.ConvertFloat32 or
                CilOperation.ConvertFloat64 or CilOperation.ConvertFloatUnsigned or CilOperation.ConvertNumeric or
                CilOperation.CheckFinite or CilOperation.LoadArrayLength or CilOperation.NewArray or
                CilOperation.LoadVirtualFunction:
                return (1, 1);
            case CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or CilOperation.Divide or
                CilOperation.DivideUnsigned or CilOperation.Remainder or CilOperation.RemainderUnsigned or
                CilOperation.BitwiseAnd or CilOperation.BitwiseOr or CilOperation.BitwiseXor or CilOperation.ShiftLeft or
                CilOperation.ShiftRightSigned or CilOperation.ShiftRightUnsigned or CilOperation.AddChecked or
                CilOperation.AddCheckedUnsigned or CilOperation.SubtractChecked or CilOperation.SubtractCheckedUnsigned or
                CilOperation.MultiplyChecked or CilOperation.MultiplyCheckedUnsigned or CilOperation.CompareEqual or
                CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
                CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned or
                CilOperation.LoadArrayElement or CilOperation.LoadArrayElementAddress:
                return (2, 1);
            case CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject:
                if (Target(instruction.Operand) is not { } key || !methods.TryGetValue(key, out var method)) return null;
                var parameters = method.Signature.ParameterTypes.Length;
                if (instruction.Operation == CilOperation.NewObject) return (parameters, 1);
                return (parameters + (method.IsStatic ? 0 : 1), method.Signature.ReturnType == CliValueKind.Void ? 0 : 1);
            default:
                return null;
        }
    }

    // An await in an async method, which the compiler lowers from runtime-async IL, calls LoadAsync through a request
    // the lowering puts right before the call (RuntimeAsyncDirectSiteEmitter): `ldftn LoadAsync; call CallDirect`, after
    // `call ContextsMayChange; brtrue; ldc.i4; call <body>; br` where the callee runs a separate body, or
    // `call CallDirectVirtual`. The request takes nothing from the stack, so the call's arguments come before it.
    private static int RuntimeAsyncCallStart(ImmutableArray<CilInstruction> instructions, int at,
        IReadOnlyDictionary<EntityKey, MethodDefinitionModel> methods)
    {
        bool Calls(int index, string helper) =>
            index >= 0 && instructions[index].Operation == CilOperation.Call &&
            Target(instructions[index].Operand) is { } key && methods.TryGetValue(key, out var method) &&
            method.Name == helper;
        if (Calls(at, "CallDirectVirtual")) return at - 1;
        if (!Calls(at, "CallDirect") || at < 1 || instructions[at - 1].Operation != CilOperation.LoadFunction) return at;
        at -= 2;
        if (at >= 4 && instructions[at].Operation == CilOperation.Branch &&
            instructions[at - 1].Operation is CilOperation.Call or CilOperation.CallVirtual &&
            instructions[at - 2].Operation == CilOperation.LoadInt32 &&
            instructions[at - 3].Operation == CilOperation.BranchIfTrue && Calls(at - 4, "ContextsMayChange"))
        {
            at -= 5;
        }
        return at;
    }

    // A piece's name names its file beside the main module's, so it is the same on every file system and in a URL.
    internal static bool IsPieceName(string name) =>
        name.Length is > 0 and <= 64 && name[0] != '-' &&
        name.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    // A C# lambda's method (<Outer>b__0_0): nothing but its delegate's creation names it.
    private static bool IsLambda(string name) => name.StartsWith('<') && name.Contains(">b__", StringComparison.Ordinal);

    private sealed class KeyComparer : IComparer<EntityKey>
    {
        public static KeyComparer Instance { get; } = new();

        public int Compare(EntityKey x, EntityKey y)
        {
            var assembly = string.CompareOrdinal(x.Assembly.ToString(), y.Assembly.ToString());
            return assembly != 0 ? assembly : x.MetadataToken.CompareTo(y.MetadataToken);
        }
    }
}
