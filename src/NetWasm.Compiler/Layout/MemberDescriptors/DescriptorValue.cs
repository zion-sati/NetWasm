// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Layout.MemberDescriptors;

// A descriptor field's value: a number of 32 bits, or an address, as wide as the target's.
internal readonly record struct DescriptorValue(int Value, bool IsAddress)
{
    internal static DescriptorValue Number(int value) => new(value, false);

    internal static DescriptorValue Address(int address) => new(address, true);
}
