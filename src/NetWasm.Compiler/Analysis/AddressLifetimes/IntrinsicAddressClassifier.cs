// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

// It has no body to read, but one whose result is no native int and that takes neither a ref struct nor a reference to one
// has nowhere to put an address, and none to find.
internal sealed class IntrinsicAddressClassifier(IAddressCarrierClassifier carriers, IGivenArgumentTypeReader given) : IIntrinsicAddressClassifier
{
    private readonly IAddressCarrierClassifier _carriers = carriers ?? throw new ArgumentNullException(nameof(carriers));
    private readonly IGivenArgumentTypeReader _given = given ?? throw new ArgumentNullException(nameof(given));

    public bool GivesBack(MethodInstanceModel intrinsic)
    {
        ArgumentNullException.ThrowIfNull(intrinsic);
        return intrinsic.Signature.ReturnSignatureType.StackKind != CliValueKind.NativeInt &&
            _given.Read(new(intrinsic, false)).All(type =>
                !_carriers.Carries(type is { StackKind: CliValueKind.ManagedAddress, ElementType: { } target } ? target : type));
    }
}
