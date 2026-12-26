// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

// x.ToString() where the receiver flow found the few types x can be of, each of which prints its type's name, is one of
// those names as text: sorting's message for a comparer that contradicts itself, which prints the comparer, reaches one
// throw helper from every sort. The names are chosen between by the object's type, so its Type is never printed.
internal sealed class PrintedReceiverProgramReducer(
    IPrintedReceiverTypeReader receivers,
    IClosedTypeNameReader names,
    IKnownTypeTextResolver texts) : IReachableProgramReducer
{
    private readonly IPrintedReceiverTypeReader _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));
    private readonly IClosedTypeNameReader _names = names ?? throw new ArgumentNullException(nameof(names));
    private readonly IKnownTypeTextResolver _texts = texts ?? throw new ArgumentNullException(nameof(texts));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        // Few programs print an object of a known type, so the methods are read only for the calls found.
        var printed = program.DispatchCallSites.Values
            .Select(site => (Site: site, Texts: Texts(site)))
            .Where(static found => !found.Texts.IsEmpty)
            .GroupBy(static found => found.Site.Caller, StringComparer.Ordinal)
            .ToDictionary(static calls => calls.Key, static calls => calls.ToDictionary(static call => call.Site.IlOffset, static call => call.Texts),
                StringComparer.Ordinal);
        if (printed.Count == 0) return ImmutableDictionary<string, CilMethodBody>.Empty;
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(static body => body.Method.CanonicalName, StringComparer.Ordinal))
        {
            if (printed.TryGetValue(method.Method.CanonicalName, out var calls) && Rewrite(method.Body, calls) is { } rewritten)
            {
                result.Add(method.Method.CanonicalName, rewritten);
            }
        }
        return result.ToImmutable();
    }

    // Each type with its text, or none where a name is not known.
    private ImmutableArray<(CliTypeIdentity Type, string Name)> Texts(DispatchCallSiteModel site)
    {
        var texts = _receivers.Read(site).Select(type => (Type: type, Name: _names.Read(TypeNameKind.DisplayName, type))).ToArray();
        return texts.All(static text => text.Name is not null) ? [.. texts.Select(static text => (text.Type, text.Name!))] : [];
    }

    private CilMethodBody? Rewrite(CilMethodBody body, Dictionary<int, ImmutableArray<(CliTypeIdentity Type, string Name)>> calls)
    {
        List<CilInstruction>[]? replacements = null;
        var locals = 0;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var call = body.Instructions[index];
            // A constrained call's receiver is an address.
            if (call.Operation != CilOperation.CallVirtual || !calls.TryGetValue(call.Offset, out var texts) ||
                index > 0 && body.Instructions[index - 1].Operation == CilOperation.Constrained)
            {
                continue;
            }
            replacements ??= [.. body.Instructions.Select(static original => new List<CilInstruction> { original })];
            replacements[index] = texts.Length == 1 ? Only(call, texts[0]) : Chosen(call, texts, body.Locals.Length + locals++);
        }
        return replacements is null ? null : RenumberedInstructions.Splice(body, replacements) with
        {
            Locals = body.Locals.AddRange(Enumerable.Repeat(CompositeFormatValues.Object.StackKind, locals)),
            LocalSignatureTypes = body.LocalSignatureTypes.AddRange(Enumerable.Repeat(CompositeFormatValues.Object, locals)),
            // A chosen text's call takes three values where ToString() took one.
            MaxStack = body.MaxStack + 2,
        };
    }

    // GetType() is kept for the exception it throws for a null object, as ToString() would.
    private static List<CilInstruction> Only(CilInstruction call, (CliTypeIdentity Type, string Name) text) =>
    [
        call with { Operation = CilOperation.GetObjectType, Operand = new CilOperand.ExactType(text.Type) },
        call with { Operation = CilOperation.Pop, Operand = new CilOperand.None() },
        Text(call, text.Name),
    ];

    private List<CilInstruction> Chosen(CilInstruction call, ImmutableArray<(CliTypeIdentity Type, string Name)> texts, int local)
    {
        var chosen = new List<CilInstruction>
        {
            call with { Operation = CilOperation.StoreLocal, Operand = new CilOperand.Index(local) },
            Text(call, texts[^1].Name),
        };
        foreach (var (type, name) in texts[..^1])
        {
            chosen.Add(call with { Operation = CilOperation.LoadLocal, Operand = new CilOperand.Index(local) });
            chosen.Add(Text(call, name));
            chosen.Add(call with { Operation = CilOperation.Call, Operand = new CilOperand.MethodInstance(_texts.Resolve(type)) });
        }
        return chosen;
    }

    private static CilInstruction Text(CilInstruction call, string name) =>
        call with { Operation = CilOperation.LoadString, Operand = new CilOperand.UserString(name) };
}
