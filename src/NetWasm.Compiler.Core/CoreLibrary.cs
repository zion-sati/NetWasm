// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

// The core library every program is compiled against, which declares System.Object and the runtime's own types. A
// program or a library may declare a type of the same name, such as its own System.Math or a System.MathF polyfill;
// that type is its own, with whatever its methods do, so a rule about one of CoreLib's types asks for CoreLib's.
public static class CoreLibrary
{
    public const string Name = "NetWasm.CoreLib";

    // Whether CoreLib declares the type.
    public static bool Declares(CliTypeIdentity type) => type.Assembly is { Name: Name };

    // Whether CoreLib declares the type a definition key names.
    public static bool Declares(EntityKey type) => type.Assembly.Name == Name;
}
