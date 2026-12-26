// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;

namespace NetWasm.Compiler.Interop;

internal interface IJSHostModuleImportFinder
{
    // The JSHost.ImportAsync calls the program reaches, with each call's module name and URL where they are constants.
    JSHostModuleImports Find(ReachableProgram program);
}

// A host binds a program's JavaScript modules before it starts, so the build must know each module JSHost.ImportAsync
// names. A name or URL is a constant when the call's argument is a string literal, a local its block stored a literal
// into, or a parameter every reachable direct caller passes a constant for. A parameter the method writes, or a local or
// parameter whose address it takes, anywhere in it, is not known: the value its block loads may not be the one stored. Parameters are followed through wrappers
// with the name and URL kept together, so a wrapper called with ("a", "a.js") and ("b", "b.js") gives those two pairs,
// and the result does not depend on whether a level inlined the wrapper. A parameter of a method the program reaches
// through dispatch, a delegate, an export or its entry point is not followed. A program that never reaches
// ImportAsync costs one look at its call sites.
internal sealed class JSHostModuleImportFinder : IJSHostModuleImportFinder
{
    private const string HostType = "System.Runtime.InteropServices.JavaScript.JSHost";
    private const string ImportMethod = "ImportAsync";

    public JSHostModuleImports Find(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        // A program that starts from the last compile's has the call sites of few methods.
        if (program.ModuleImports is { } found) return found;
        var sites = program.ManagedCallSites.Values.Where(site => IsImport(site.Target)).ToArray();
        var addressTaken = program.CallableMethods.Values.Any(IsImport);
        if (sites.Length == 0 && !addressTaken) return JSHostModuleImports.None;
        var session = new ImportArgumentResolution(program);
        var imports = new List<HostInteropModuleImport>();
        foreach (var site in sites.OrderBy(site => site.Key.Caller.CanonicalName, StringComparer.Ordinal)
                     .ThenBy(site => site.Key.InstructionOffset))
        {
            var caller = session.Body(site.Key.Caller.CanonicalName);
            var label = caller is null
                ? site.Key.Caller.CanonicalName
                : $"{Display(caller.Method)} (IL_{site.Key.InstructionOffset:x4})";
            if (caller is null || site.Operation is not (ManagedCallOperation.Direct or ManagedCallOperation.Virtual))
            {
                // A delegate or function pointer to ImportAsync: its arguments come from wherever it is invoked.
                imports.Add(new(null, null, caller is null ? label : $"{label}, a delegate or function pointer to JSHost.ImportAsync"));
                continue;
            }
            foreach (var pair in session.ResolveArguments(caller, site.Key.InstructionOffset, 3, [0, 1]))
            {
                imports.Add(new(pair[0], pair[1], label));
            }
        }
        if (addressTaken)
        {
            imports.Add(new(null, null, "a delegate or function pointer to JSHost.ImportAsync"));
        }
        return new([.. imports.Distinct()], [.. sites.Select(site => site.Target.CanonicalName).Concat(session.Followed).Distinct().Order(StringComparer.Ordinal)]);
    }

    private static bool IsImport(MethodInstanceModel method) =>
        method.Definition.Name == ImportMethod && method.Definition.IsStatic &&
        method.DeclaringType.FullName == HostType;

    private static string Display(MethodInstanceModel method) => $"{method.DeclaringType.FullName}::{method.Definition.Name}";

    // A value a block's stack holds: a string literal, a parameter of the method, or anything else.
    private abstract record Producer
    {
        public sealed record Literal(string Value) : Producer;

        public sealed record Parameter(int Index) : Producer;

        public sealed record Unknown : Producer
        {
            public static Unknown Value { get; } = new();
        }
    }

    // One Find's indexes and memo: method bodies by canonical name, call sites by target, and each method's resolved
    // parameter tuples.
    private sealed class ImportArgumentResolution(ReachableProgram program)
    {
        private Dictionary<string, ManagedMethodBody>? _bodies;
        private Dictionary<string, List<ManagedCallSite>>? _callers;
        private readonly Dictionary<string, List<string?[]>> _resolved = new(StringComparer.Ordinal);
        private readonly HashSet<string> _resolving = new(StringComparer.Ordinal);

        // The methods whose callers were read.
        internal HashSet<string> Followed { get; } = new(StringComparer.Ordinal);

        private readonly Dictionary<string, Overwritable> _overwritable = new(StringComparer.Ordinal);

        internal ManagedMethodBody? Body(string canonicalName)
        {
            _bodies ??= program.Methods.Values.Concat(program.ConstructedMethods.Values)
                .GroupBy(body => body.Method.CanonicalName, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            return _bodies.GetValueOrDefault(canonicalName);
        }

        // The values of the chosen arguments of the call at offset, as tuples: one per way constants reach it, with
        // null where a value is not a constant.
        internal List<string?[]> ResolveArguments(ManagedMethodBody caller, int offset, int argumentCount, int[] chosen)
        {
            var producers = Producers(caller, offset, argumentCount);
            return Resolve(caller.Method, [.. chosen.Select(index => producers[index])]);
        }

        private List<string?[]> Resolve(MethodInstanceModel method, Producer[] producers)
        {
            var parameters = producers.OfType<Producer.Parameter>().Select(parameter => parameter.Index).Distinct().Order().ToArray();
            if (parameters.Length == 0) return [[.. producers.Select(Value)]];
            var callerTuples = ResolveParameters(method, parameters);
            return [.. callerTuples.Select(values => producers.Select(producer => producer switch
            {
                Producer.Parameter parameter => values[Array.IndexOf(parameters, parameter.Index)],
                _ => Value(producer),
            }).ToArray())];
        }

        private static string? Value(Producer producer) => producer is Producer.Literal literal ? literal.Value : null;

        // What every reachable direct caller passes for these parameters, or one tuple of nulls where that is not
        // known.
        private List<string?[]> ResolveParameters(MethodInstanceModel method, int[] parameters)
        {
            var key = $"{method.CanonicalName}\u0000{string.Join(",", parameters)}";
            if (_resolved.TryGetValue(key, out var known)) return known;
            var unknown = new List<string?[]> { new string?[parameters.Length] };
            if (!_resolving.Add(key)) return unknown;
            try
            {
                var result = Follow(method) ? CallerTuples(method, parameters) : null;
                result = result is null || result.Count == 0 ? unknown : result;
                _resolved[key] = result;
                return result;
            }
            finally
            {
                _resolving.Remove(key);
            }
        }

        // A known-argument copy shares its method's key, but only the direct calls that pass its values reach it.
        private bool Follow(MethodInstanceModel method) =>
            !method.Definition.IsVirtual &&
            !program.CallableMethods.ContainsKey(method.CanonicalName) &&
            (method.KnownArguments is not null ||
                !program.Exports.Any(export => export.Method == method.Definition.Key) &&
                program.EntryPoint?.Key != method.Definition.Key);

        private List<string?[]>? CallerTuples(MethodInstanceModel method, int[] parameters)
        {
            Followed.Add(method.CanonicalName);
            _callers ??= program.ManagedCallSites.Values
                .GroupBy(site => site.Target.CanonicalName, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
            if (!_callers.TryGetValue(method.CanonicalName, out var sites)) return null;
            var tuples = new List<string?[]>();
            foreach (var site in sites)
            {
                if (site.Operation is not (ManagedCallOperation.Direct or ManagedCallOperation.Virtual or ManagedCallOperation.Construct) ||
                    Body(site.Key.Caller.CanonicalName) is not { } caller)
                {
                    return null;
                }
                // A constructor call pushes no this: parameter i of the constructor is its argument i - 1.
                var constructs = site.Operation == ManagedCallOperation.Construct;
                var shift = constructs && !method.Definition.IsStatic ? 1 : 0;
                if (shift != 0 && parameters.Contains(0)) return null;
                var argumentCount = method.CallStackEffect(constructs ? CilOperation.NewObject : CilOperation.Call).Pops;
                tuples.AddRange(ResolveArguments(caller, site.Key.InstructionOffset, argumentCount,
                    [.. parameters.Select(parameter => parameter - shift)]));
            }
            return [.. tuples.DistinctBy(tuple => string.Join("\u0000", tuple.Select(value => value ?? "\u0001")))];
        }

        // The producers of a call's arguments, first argument first, from its block's instructions before it. A value
        // the block received from another is not known.
        private Producer[] Producers(ManagedMethodBody body, int offset, int argumentCount)
        {
            var block = body.ControlFlow.Graph.Blocks.FirstOrDefault(candidate =>
                candidate.Instructions.Any(instruction => instruction.Offset == offset));
            var result = Enumerable.Repeat<Producer>(Producer.Unknown.Value, argumentCount).ToArray();
            if (block is null) return result;
            var overwritable = OverwritableIn(body);
            var stack = new List<Producer>();
            var locals = new Dictionary<int, Producer>();
            foreach (var instruction in block.Instructions.TakeWhile(instruction => instruction.Offset != offset))
            {
                Step(body, overwritable, instruction, stack, locals);
            }
            for (var argument = argumentCount - 1; argument >= 0; argument--) result[argument] = Pop(stack);
            return result;
        }

        // The parameters a body writes or takes the address of, and the locals it takes the address of.
        private sealed record Overwritable(HashSet<int> Parameters, HashSet<int> Locals);

        private Overwritable OverwritableIn(ManagedMethodBody body)
        {
            if (_overwritable.TryGetValue(body.Method.CanonicalName, out var known)) return known;
            var result = new Overwritable([], []);
            foreach (var instruction in body.Body.Instructions)
            {
                switch (instruction.Operation, instruction.Operand)
                {
                    case (CilOperation.StoreArgument or CilOperation.LoadArgumentAddress, CilOperand.Index index):
                        result.Parameters.Add(index.Value);
                        break;
                    case (CilOperation.LoadLocalAddress, CilOperand.Index index):
                        result.Locals.Add(index.Value);
                        break;
                }
            }
            _overwritable[body.Method.CanonicalName] = result;
            return result;
        }

        private void Step(ManagedMethodBody body, Overwritable overwritable, CilInstruction instruction, List<Producer> stack,
            Dictionary<int, Producer> locals)
        {
            switch (instruction.Operation, instruction.Operand)
            {
                case (CilOperation.LoadString, CilOperand.UserString text):
                    stack.Add(new Producer.Literal(text.Value));
                    return;
                case (CilOperation.LoadArgument, CilOperand.Index index):
                    stack.Add(overwritable.Parameters.Contains(index.Value)
                        ? Producer.Unknown.Value
                        : new Producer.Parameter(index.Value));
                    return;
                case (CilOperation.LoadLocal, CilOperand.Index index):
                    stack.Add(overwritable.Locals.Contains(index.Value)
                        ? Producer.Unknown.Value
                        : locals.GetValueOrDefault(index.Value, Producer.Unknown.Value));
                    return;
                case (CilOperation.StoreLocal, CilOperand.Index index):
                    locals[index.Value] = Pop(stack);
                    return;
                case (CilOperation.Duplicate, _):
                    var top = Pop(stack);
                    stack.Add(top);
                    stack.Add(top);
                    return;
            }
            if (Effect(body, instruction) is not var (pops, pushes))
            {
                stack.Clear();
                return;
            }
            for (var pop = 0; pop < pops; pop++) Pop(stack);
            for (var push = 0; push < pushes; push++) stack.Add(Producer.Unknown.Value);
        }

        private (int Pops, int Pushes)? Effect(ManagedMethodBody body, CilInstruction instruction)
        {
            switch (instruction.Operation)
            {
                case CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject:
                    if (!program.ManagedCallSites.TryGetValue(
                            new ManagedCallSiteKey(new ManagedMethodIdentity(body.Method.CanonicalName), instruction.Offset),
                            out var site))
                    {
                        return null;
                    }
                    return site.Target.CallStackEffect(instruction.Operation);
                case CilOperation.CallIndirect when instruction.Operand is CilOperand.CallSite callSite:
                    return callSite.Signature.IndirectCallStackEffect();
                default:
                    return CilStackEffects.Of(instruction);
            }
        }

        private static Producer Pop(List<Producer> stack)
        {
            if (stack.Count == 0) return Producer.Unknown.Value;
            var top = stack[^1];
            stack.RemoveAt(stack.Count - 1);
            return top;
        }
    }
}
