// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

// A straight-line body built instruction by instruction, with each one's entry stack and where every value on it came from.
internal sealed class HandlerCode
{
    public static readonly AssemblyIdentity Assembly = new("Handlers");
    public static readonly CliTypeIdentity DefaultHandler = Type("System.Runtime.CompilerServices", "DefaultInterpolatedStringHandler");
    public static readonly CliTypeIdentity BuilderHandler = Type("System.Text", "StringBuilder+AppendInterpolatedStringHandler");
    public static readonly CliTypeIdentity Builder = Type("System.Text", "StringBuilder");
    public static readonly CliTypeIdentity Provider = Type("System", "IFormatProvider");
    public static readonly CliTypeIdentity Int = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    public static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    private readonly List<CilInstruction> _code = [];
    private readonly List<int> _stack = [];
    private readonly Dictionary<int, ImmutableArray<int?>> _producers = [];
    private readonly Dictionary<int, HashSet<int>> _consumers = [];
    private readonly HashSet<int> _merged = [];
    private readonly HashSet<int> _unreached = [];

    public int Count => _code.Count;

    public CilMethodBody Body => new(Method("Caller", Text).Definition, 8, [], [.. _code]);

    public ImmutableDictionary<int, ImmutableArray<CliValueKind>> Stacks => _producers
        .Where(entry => !_unreached.Contains(entry.Key))
        .ToImmutableDictionary(entry => entry.Key, entry => entry.Value.Select(_ => CliValueKind.ManagedReference).ToImmutableArray());

    public StackSlotOrigins Origins => new(
        _producers.ToImmutableDictionary(entry => entry.Key,
            entry => entry.Value.Select(producer => producer is { } index && _merged.Contains(index) ? null : producer).ToImmutableArray()),
        _consumers.ToDictionary(entry => entry.Key, entry => entry.Value.ToHashSet()),
        new Dictionary<int, HashSet<int>>(),
        _merged);

    public HandlerBody Analyzed => new(Body, Stacks, Origins);

    public HandlerCode Add(CilOperation operation, CilOperand? operand = null, int pops = 0, int pushes = 1)
    {
        var index = _code.Count;
        _producers.Add(index, [.. _stack.Select(producer => (int?)producer)]);
        foreach (var popped in _stack.TakeLast(pops))
        {
            if (!_consumers.TryGetValue(popped, out var readers)) _consumers.Add(popped, readers = []);
            readers.Add(index);
        }
        _stack.RemoveRange(_stack.Count - pops, pops);
        for (var push = 0; push < pushes; push++) _stack.Add(index);
        _code.Add(new(index, index + 1, operation, operand ?? new CilOperand.None()));
        return this;
    }

    // The last value pushed meets another on some path.
    public HandlerCode Merged()
    {
        _merged.Add(_code.Count - 1);
        return this;
    }

    // No path reaches the last instruction, so it has no stack.
    public HandlerCode Unreached()
    {
        _unreached.Add(_code.Count - 1);
        return this;
    }

    public HandlerCode Address(int local) => Add(CilOperation.LoadLocalAddress, new CilOperand.Index(local));

    public HandlerCode Load(int local) => Add(CilOperation.LoadLocal, new CilOperand.Index(local));

    public HandlerCode Store(int local) => Add(CilOperation.StoreLocal, new CilOperand.Index(local), pops: 1, pushes: 0);

    public HandlerCode Argument() => Add(CilOperation.LoadArgument, new CilOperand.Index(0));

    public HandlerCode Null() => Add(CilOperation.LoadNull);

    public HandlerCode String(string value) => Add(CilOperation.LoadString, new CilOperand.UserString(value));

    public HandlerCode Call(MethodInstanceModel method, int pops, int pushes = 0, CilOperation operation = CilOperation.Call) =>
        Add(operation, new CilOperand.MethodInstance(method), pops, pushes);

    // An instance method, generic over the arguments.
    public static MethodInstanceModel Method(string name, CliTypeIdentity owner, CliTypeIdentity[]? arguments = null,
        bool isStatic = false, int? arity = null, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [.. parameters]);
        return new(new(new(Assembly, 0x06000001), new(Assembly, 0x02000001), name, isStatic, signature, 1)
        {
            GenericArity = arity ?? arguments?.Length ?? 0,
        }, owner, [.. arguments ?? []], signature);
    }

    public static CliTypeIdentity Type(string @namespace, string name) => CliTypeIdentity.Named(Assembly, @namespace, name, isValueType: false);
}

// The method a call's operand names; none where it names none.
internal sealed class OperandMethods : ICalledMethodResolver
{
    public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;
}
