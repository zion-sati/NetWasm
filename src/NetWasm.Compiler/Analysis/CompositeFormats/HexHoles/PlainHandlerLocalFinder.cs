// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;

// A handler has a custom formatter only from a provider its constructor took, so every handler the local holds must be
// built without one: each address of the local is read only by calls to the handler's own members, a constructor without
// a provider or with null or the invariant culture (whose GetFormat gives no formatter), or to the members of
// StringBuilder or string that take the handler by reference to finish it; the local is never stored to as a whole. Any
// other reader, a dup, a store or a path that meets the address with another value leaves the local out. Each address is
// checked once, so the rule is linear in the body.
internal sealed class PlainHandlerLocalFinder(
    ICalledMethodResolver calledMethods,
    IProviderLocalFinder providerLocals,
    IPlainProviderClassifier plainProviders) : IPlainHandlerLocalFinder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));
    private readonly IProviderLocalFinder _providerLocals = providerLocals ??
        throw new ArgumentNullException(nameof(providerLocals));
    private readonly IPlainProviderClassifier _plainProviders = plainProviders ??
        throw new ArgumentNullException(nameof(plainProviders));

    public IReadOnlyDictionary<int, bool> Find(HandlerBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var providers = _providerLocals.Find(body);
        var plain = new Dictionary<int, bool>();
        for (var index = 0; index < body.Body.Instructions.Length; index++)
        {
            switch (body.Body.Instructions[index])
            {
                case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } }:
                    plain[stored] = false;
                    break;
                case { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var addressed } }
                    when plain.GetValueOrDefault(addressed, true):
                    plain[addressed] = ReadOnlyByPlainHandlerCalls(body, providers, index);
                    break;
            }
        }
        return plain;
    }

    // Whether the address the instruction pushed is read, on every path, only by the calls a handler without a custom
    // formatter is built, written and finished with.
    private bool ReadOnlyByPlainHandlerCalls(
        HandlerBody body, IReadOnlyDictionary<int, bool> providers, int address)
    {
        var readers = body.Origins.ReadersOf(address);
        if (readers.IsEmpty)
        {
            return false;
        }
        foreach (var reader in readers)
        {
            var instruction = body.Body.Instructions[reader];
            if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
                _calledMethods.Resolve(instruction) is not { } method)
            {
                return false;
            }
            if (method.DeclaringType.FullName is { } declaring && InterpolatedHandlers.Helpers.ContainsKey(declaring))
            {
                if (method.Definition.Name == ".ctor" && !WithoutCustomFormatter(body, providers, reader, method))
                {
                    return false;
                }
            }
            else if (method.DeclaringType.CanonicalName != "primitive:string" &&
                method.DeclaringType.FullName != "System.Text.StringBuilder")
            {
                return false;
            }
        }
        return true;
    }

    // A handler constructor with no provider, or with a provider that is null or the invariant culture, directly or
    // through a local that holds only those.
    private bool WithoutCustomFormatter(
        HandlerBody body, IReadOnlyDictionary<int, bool> providers, int constructor, MethodInstanceModel method)
    {
        var parameters = method.Definition.Signature.ParameterSignatureTypes;
        var provider = -1;
        for (var index = 0; index < parameters.Length; index++)
        {
            if (parameters[index].FullName == "System.IFormatProvider")
            {
                provider = index;
            }
        }
        if (provider < 0)
        {
            return true;
        }
        // The constructor reads the handler's address, so it is reached and its stack recorded.
        var offset = body.Body.Instructions[constructor].Offset;
        var stack = body.Stacks[offset];
        if (body.Origins.Producer(offset, stack.Length - parameters.Length + provider) is not { } value)
        {
            return false;
        }
        var pushed = body.Body.Instructions[value];
        return pushed.Operation == CilOperation.LoadLocal
            ? providers.GetValueOrDefault(((CilOperand.Index)pushed.Operand).Value)
            : _plainProviders.IsPlain(pushed);
    }
}
