// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Splitting;

internal interface ICodeSplittingRootFinder
{
    // Each piece's roots, by piece name: the lambdas the program's split calls pass, read from each reached method's IL.
    ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>> Find(
        MetadataCompilationSnapshot metadata, ReachableProgram program, CodeSplittingApi api);
}

/// <summary>
/// Finds the program's split calls (<c>LazyModule.LoadAsync</c> and methods marked [LazyLoadForwarder]) in the reached
/// methods' IL and reports each call it cannot split.
/// </summary>
internal sealed class CodeSplittingRootFinder(
    IMethodBodyReaderFactory bodies,
    ISymbolFormatterFactory symbols,
    IIncomingBranchesFactory incomingBranches,
    ILazyLoadForwarderReader forwarderAttributes,
    ISplitCallMatcher calls,
    ILogger<CodeSplittingRootFinder> logger) : ICodeSplittingRootFinder
{
    private const string LoadAsyncName = "NetWasm.Splitting.LazyModule.LoadAsync";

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

    public ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>> Find(
        MetadataCompilationSnapshot metadata, ReachableProgram program, CodeSplittingApi api)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(api);
        var methods = api.Methods;
        var loads = api.Loads;
        var library = api.Library;
        var formatter = symbols.Create(metadata);

        // The calls, in each reached method's IL as written.
        var reader = bodies.Create(metadata);
        var assemblies = metadata.Assemblies.ToDictionary(assembly => assembly.Identity);
        // The decoder reads a field operand as an instance of the field, or as the key of its definition in one of the
        // compile's assemblies.
        string FieldName(CilOperand operand)
        {
            if (operand is CilOperand.FieldInstance field) return field.Value.Definition.Name;
            var key = ((CilOperand.Entity)operand).Key;
            return assemblies[key.Assembly].Fields[key.MetadataToken].Name;
        }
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
                switch (forwarderAttributes.Read(assembly.Reader, assembly.Tokens.InImage(key.MetadataToken), method.Signature.ParameterTypes.Length))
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
                    instruction.Operand.CalledMethod() is not { } target)
                {
                    continue;
                }
                int trailing;
                if (loads.Contains(target)) trailing = 0;
                else if (Forwarder(target) is { } arguments) trailing = arguments;
                else continue;
                branches ??= incomingBranches.Create(body.Instructions);
                switch (calls.Match(body.Instructions, branches, index, methods, FieldName, trailing))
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
        return roots.ToImmutableSortedDictionary(
            pair => pair.Key, pair => pair.Value.ToImmutableSortedSet(KeyComparer.Instance), StringComparer.Ordinal);
    }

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
