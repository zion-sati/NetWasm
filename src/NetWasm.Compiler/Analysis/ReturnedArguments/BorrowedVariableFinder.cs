// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Core;
using Slot = (bool Argument, int Index);

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

internal sealed class BorrowedVariableFinder(ICalledMethodResolver calledMethods, IPassedAddressLifetimeReader lifetimes) : IBorrowedVariableFinder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IPassedAddressLifetimeReader _lifetimes = lifetimes ?? throw new ArgumentNullException(nameof(lifetimes));

    public ImmutableHashSet<Slot> Find(AddressedBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var borrowed = new HashSet<Slot>();
        var shared = new HashSet<Slot>();
        for (var index = 0; index < body.Body.Instructions.Length; index++)
        {
            if (VariableAddress.Of(body.Body.Instructions[index]) is not { } variable) continue;
            (IsLent(body, index) ? borrowed : shared).Add(variable);
        }
        borrowed.ExceptWith(shared);
        return [.. borrowed];
    }

    private bool IsLent(AddressedBody body, int address) =>
        body.Origins.ConsumersOf(address) is { } consumers && consumers.All(consumer => IsBorrower(body, address, consumer));

    private bool IsBorrower(AddressedBody body, int address, int consumer)
    {
        var instruction = body.Body.Instructions[consumer];
        var depth = body.Validated.InstructionEntryStacks[instruction.Offset].Length;
        return instruction.Operation switch
        {
            CilOperation.LoadObject or CilOperation.InitializeObject => true,
            // The address stored through, and not the value stored.
            CilOperation.StoreObject => body.Origins.Producer(consumer, depth - 1) != address,
            CilOperation.Call or CilOperation.CallVirtual => _calledMethods.Resolve(instruction) is { } callee &&
                Enumerable.Range(0, callee.ArgumentCount)
                    .Where(argument => body.Origins.Producer(consumer, depth - callee.ArgumentCount + argument) == address)
                    .All(argument => !_lifetimes.Outlives(callee, argument)),
            _ => false,
        };
    }
}
