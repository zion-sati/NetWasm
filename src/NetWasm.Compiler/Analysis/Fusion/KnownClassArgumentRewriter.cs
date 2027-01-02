// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// The rules for what a method knows of the values it holds, with each argument whose class a copy knows held in a local, as
// it would be once inlined: what a test shows of a local is known after it, so a call on it can be the class's own. Where
// the rules find nothing the argument stays one.
internal sealed class KnownClassArgumentRewriter(ICopyArgumentTypeReader types, IMethodSpecializer heldValues) : IMethodRewriteRule
{
    private readonly ICopyArgumentTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodSpecializer _heldValues = heldValues ?? throw new ArgumentNullException(nameof(heldValues));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.MethodInstance?.KnownArguments?.Arguments.Any(static argument => argument.Value is KnownObjectOrNull) != true) return body;
        var types = _types.Read(body);
        if (types.Count == 0) return body;
        var held = Held(body, types);
        var written = _heldValues.Rewrite(held);
        return ReferenceEquals(written, held) ? body : written;
    }

    private static CilMethodBody Held(CilMethodBody body, IReadOnlyDictionary<int, CliTypeIdentity> types)
    {
        var held = types.OrderBy(static argument => argument.Key)
            .Select((argument, index) => (Argument: argument.Key, Type: argument.Value, Local: body.Locals.Length + index)).ToArray();
        var locals = held.ToDictionary(static argument => argument.Argument, static argument => new CilOperand.Index(argument.Local));
        List<CilInstruction>[] replacements =
        [
            .. body.Instructions.Select(instruction => new List<CilInstruction>
            {
                instruction is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } && locals.TryGetValue(argument, out var local)
                    ? instruction with { Operation = CilOperation.LoadLocal, Operand = local }
                    : instruction,
            }),
        ];
        var entry = held.SelectMany(static argument => new CilInstruction[]
        {
            new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(argument.Argument)),
            new(0, 1, CilOperation.StoreLocal, new CilOperand.Index(argument.Local)),
        }).ToArray();
        return RenumberedInstructions.Splice(body, replacements, entry) with
        {
            Locals = body.Locals.AddRange(held.Select(static argument => argument.Type.StackKind)),
            LocalSignatureTypes = body.LocalSignatureTypes.AddRange(held.Select(static argument => argument.Type)),
        };
    }
}
