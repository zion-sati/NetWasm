// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A local that holds null or one new object says two things: whether it holds the object, which becomes a local of its own
// that is 0 or 1, and which object, which the object's own local says. An iterator replaced by its fields leaves such a
// local, its source's enumerator: null until the first MoveNext, and tested by the finally that disposes it. With only its
// own local left, object replacement can follow the object.
internal sealed class NullOrObjectLocalRewriter(INullOrObjectLocalFinder locals, IHeldObjectCallReader calls) : IMethodRewriteRule
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    private readonly INullOrObjectLocalFinder _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IHeldObjectCallReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var found = _locals.Find(body);
        if (found.IsEmpty) return body;
        var instructions = body.Instructions.ToBuilder();
        for (var position = 0; position < found.Length; position++)
        {
            var local = found[position];
            var held = new CilOperand.Index(body.Locals.Length + position);
            foreach (var store in local.NullStores) Store(store, 0);
            foreach (var store in local.ObjectStores) Store(store, 1);
            foreach (var test in local.Tests) instructions[test] = instructions[test] with { Operand = held };
            foreach (var load in local.Objects) instructions[load] = instructions[load] with { Operand = new CilOperand.Index(local.Source) };
            foreach (var (call, target) in _calls.Read(body, local))
            {
                instructions[call] = instructions[call] with { Operation = CilOperation.Call, Operand = new CilOperand.MethodInstance(target) };
            }

            void Store(int store, int value)
            {
                instructions[store - 1] = instructions[store - 1] with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(value) };
                instructions[store] = instructions[store] with { Operand = held };
            }
        }
        return body with
        {
            Instructions = instructions.ToImmutable(),
            Locals = body.Locals.AddRange(Enumerable.Repeat(CliValueKind.I4, found.Length)),
            LocalSignatureTypes = body.LocalSignatureTypes.AddRange(Enumerable.Repeat(Int32, found.Length)),
        };
    }
}
