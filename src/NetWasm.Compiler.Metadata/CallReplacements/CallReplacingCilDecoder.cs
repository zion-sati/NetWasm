// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.CallReplacements;

// Decodes a body with its replaced calls calling their targets, so everything that reads the body sees only those. A
// replaced instruction keeps its place: it takes and leaves the same stack values.
internal sealed class CallReplacingCilDecoder(
    ICilDecoder decoder,
    ImmutableDictionary<CallReplacementSite, EntityKey> replacements,
    IManagedAssemblyResolver assemblies,
    IMetadataMethodReferenceResolver methods) : ICilDecoder
{
    private readonly ICilDecoder _decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
    private readonly ImmutableDictionary<CallReplacementSite, EntityKey> _replacements = replacements ??
        throw new ArgumentNullException(nameof(replacements));
    private readonly IManagedAssemblyResolver _assemblies = assemblies ?? throw new ArgumentNullException(nameof(assemblies));
    private readonly IMetadataMethodReferenceResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public CilMethodBody Decode(ManagedAssembly assembly, MethodInstanceModel methodInstance)
    {
        var body = _decoder.Decode(assembly, methodInstance);
        var caller = body.Method.Key;
        return body.Instructions.Any(instruction => Target(caller, instruction) is not null)
            ? body with { Instructions = [.. body.Instructions.Select(instruction => Replace(caller, instruction))] }
            : body;
    }

    private CilInstruction Replace(EntityKey caller, CilInstruction instruction) =>
        Target(caller, instruction) is { } target
            ? instruction with
            {
                Operation = CilOperation.Call,
                Operand = new CilOperand.MethodInstance(_methods.Resolve(_assemblies.Resolve(target.Assembly).Metadata,
                    target.MetadataToken, target.ToString(), instruction.SourceOffset)),
            }
            : instruction;

    // Decoding may copy a call (a finally block's, for each way out of it); every copy keeps the offset it came from.
    private EntityKey? Target(EntityKey caller, CilInstruction instruction) =>
        instruction.Operation is CilOperation.Call or CilOperation.NewObject &&
        _replacements.TryGetValue(new(caller, instruction.SourceOffset), out var target)
            ? target
            : null;
}
