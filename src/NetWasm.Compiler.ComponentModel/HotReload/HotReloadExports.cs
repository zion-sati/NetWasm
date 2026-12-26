// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.HotReload;

/// <summary>What a hot-reload build's module exports for its patches, each named with <see cref="Prefix"/>.</summary>
public static class HotReloadExports
{
    public const string Prefix = "netwasm.hotreload.";

    /// <summary>The module a patch names in its imports, which the running instance's exports are given for.</summary>
    public const string Module = "netwasm.hotreload";

    /// <summary>The custom section of a module and of a patch that says which build each is (<see cref="HotReloadBuild"/>), as JSON.</summary>
    public const string BuildSection = Prefix + "build";

    /// <summary>The function table: slot N holds the application module's function N, and those after its last are a patch's to fill.</summary>
    public const string Table = Prefix + "table";
    public const string Memory = Prefix + "memory";

    /// <summary>Tells the program's update handlers that it has an edit; a program without handlers does not export it.</summary>
    public const string Updated = Prefix + "updated";

    /// <summary>The exported tags and globals, each followed by its index.</summary>
    public const string Tag = Prefix + "tag";
    public const string Global = Prefix + "global";
}
