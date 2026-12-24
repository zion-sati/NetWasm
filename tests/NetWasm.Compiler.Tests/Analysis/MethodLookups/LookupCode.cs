// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.MethodLookups;

// A body built instruction by instruction, with each one's entry stack.
internal sealed class LookupCode
{
    private static readonly MethodDefinitionModel Method = new(
        new(LookupWorld.Assembly, 0x06001000), new(LookupWorld.Assembly, 0x02001000), "Caller", true, MethodSignatureModel.Create(CliValueKind.Void), 1);

    private readonly List<CilInstruction> _code = [];
    private readonly Dictionary<int, ImmutableArray<CliValueKind>> _stacks = [];
    private int _depth;

    public int Count => _code.Count;

    public CilMethodBody Body => new(Method, 8, [], [.. _code]);

    public Dictionary<int, ImmutableArray<CliValueKind>> Stacks => _stacks;

    public StackSlotProducers Producers => new(Body, _stacks);

    public LookupCode Add(CilOperation operation, CilOperand? operand = null, int pops = 0, int pushes = 1)
    {
        _stacks.Add(_code.Count, [.. Enumerable.Repeat(CliValueKind.ManagedReference, _depth)]);
        _code.Add(new(_code.Count, _code.Count + 1, operation, operand ?? new CilOperand.None()));
        _depth += pushes - pops;
        return this;
    }

    // typeof(type)
    public LookupCode Type(CliTypeIdentity type) => Add(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(type))
        .Add(CilOperation.MaterializeType, new CilOperand.TypeIdentity(type), pops: 1);

    public LookupCode Name(string name) => Add(CilOperation.LoadString, new CilOperand.UserString(name));

    public LookupCode Int(int value) => Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    public LookupCode Null() => Add(CilOperation.LoadNull);

    public LookupCode Call(MethodInstanceModel method, int pops) =>
        Add(CilOperation.CallVirtual, new CilOperand.MethodInstance(method), pops);

    // new Type[count]
    public LookupCode NewArray(int count) => Int(count).Add(CilOperation.NewArray, pops: 1);

    public LookupCode Store() => Add(CilOperation.StoreArrayElementReference, pops: 3, pushes: 0);

    // [index] = typeof(type)
    public LookupCode Element(int index, CliTypeIdentity type) => Copy().Int(index).Type(type).Store();

    public LookupCode Copy() => Add(CilOperation.Duplicate, pops: 1, pushes: 2);
}
