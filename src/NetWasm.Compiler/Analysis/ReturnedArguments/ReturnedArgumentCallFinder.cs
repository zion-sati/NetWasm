// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;
using Slot = (bool Argument, int Index);

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

// Only a method the call names for certain can have a copy. In a protected block, a handler could see that a callee which threw
// had already written to the variable. A variable the call can reach by two of its arguments stays one place in memory, and so
// does one written after its address was loaded, whose value at the call is not the one at the load.
internal sealed class ReturnedArgumentCallFinder(
    ICalledMethodResolver calledMethods,
    IKnownArgumentCopyClassifier copies,
    IBorrowedVariableFinder borrowed,
    IOverwrittenVariableAddressFinder overwritten,
    IReturnableArgumentClassifier returnable,
    IReturnedValueCounter values,
    ISlotDeclaredTypeReader types) : IReturnedArgumentCallFinder
{
    // As many as a struct returns in Wasm results (StructResultClassifier.MaximumResults).
    internal const int MaximumValues = 4;

    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IKnownArgumentCopyClassifier _copies = copies ?? throw new ArgumentNullException(nameof(copies));
    private readonly IBorrowedVariableFinder _borrowed = borrowed ?? throw new ArgumentNullException(nameof(borrowed));
    private readonly IOverwrittenVariableAddressFinder _overwritten = overwritten ?? throw new ArgumentNullException(nameof(overwritten));
    private readonly IReturnableArgumentClassifier _returnable = returnable ?? throw new ArgumentNullException(nameof(returnable));
    private readonly IReturnedValueCounter _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly ISlotDeclaredTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));

    public ImmutableArray<ReturnedArgumentCall> Find(AddressedBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var borrowed = _borrowed.Find(body);
        if (borrowed.IsEmpty) return [];
        var overwritten = _overwritten.Find(body);
        var found = ImmutableArray.CreateBuilder<ReturnedArgumentCall>();
        for (var index = 0; index < body.Body.Instructions.Length; index++)
        {
            if (Callee(body, index) is { } callee && Lent(body, borrowed, overwritten, index, callee) is { IsEmpty: false } lent) found.Add(new(index, callee, lent));
        }
        return found.ToImmutable();
    }

    private MethodInstanceModel? Callee(AddressedBody body, int index)
    {
        var call = body.Body.Instructions[index];
        return call.Operation is CilOperation.Call or CilOperation.CallVirtual && CilPrefixes.StandsAlone(body.Body.Instructions, index) &&
            _calledMethods.Resolve(call) is { ReturnedArguments: null } callee &&
            !(call.Operation == CilOperation.CallVirtual && callee.Definition.IsVirtual) && _copies.Copies(callee.WithoutKnownArguments()) &&
            body.Validated.InstructionEntryStacks.ContainsKey(call.Offset) &&
            !body.Body.ExceptionRegions.Any(region => call.Offset >= region.TryOffset && call.Offset < region.TryOffset + region.TryLength)
                ? callee
                : null;
    }

    private ImmutableArray<LentVariable> Lent(
        AddressedBody body, ImmutableHashSet<Slot> borrowed, ImmutableHashSet<int> overwritten, int call, MethodInstanceModel callee)
    {
        if (_values.Count(callee.Signature.ReturnSignatureType) is not { } count) return [];
        var arguments = callee.GetArgumentTypes();
        var first = body.Validated.InstructionEntryStacks[body.Body.Instructions[call].Offset].Length - arguments.Length;
        var addresses = arguments.Select((_, argument) => body.Origins.SoleProducer(call, first + argument)).ToArray();
        var passed = addresses.Select(address => address is { } load ? VariableAddress.Of(body.Body.Instructions[load]) : null).ToArray();
        var lent = ImmutableArray.CreateBuilder<LentVariable>();
        for (var argument = callee.FirstParameterArgument; argument < arguments.Length; argument++)
        {
            if (passed[argument] is not { } variable || !borrowed.Contains(variable) || overwritten.Contains(addresses[argument]!.Value) ||
                passed.Count(other => other == variable) != 1 ||
                arguments[argument].Unmodified() is not { StackKind: CliValueKind.ManagedAddress, ElementType: { } referred } ||
                referred.Unmodified() is var type && !type.Equals(_types.Read(body.Body, variable)) ||
                _values.Count(type) is not (> 0 and var more) || count + more > MaximumValues || !_returnable.CanReturn(callee, argument))
            {
                continue;
            }
            count += more;
            lent.Add(new(argument, addresses[argument]!.Value, variable, type));
        }
        return lent.ToImmutable();
    }
}
