// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed record StaticInitializerGuard(
    ProgramNumber Address,
    EntityKey? Direct,
    string? Constructed)
{
    public StaticInitializerGuard(int address, EntityKey? direct, string? constructed)
        : this(new ProgramNumber(ProgramNumberKind.InitializerGuard, address), direct, constructed)
    {
    }

    public OptionalFunctionIndex FunctionIndex { get; init; }

    public static string KeyFor(EntityKey initializer) =>
        $"{initializer.Assembly.Name}:0x{initializer.MetadataToken:x8}";
}
