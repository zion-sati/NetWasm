// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>A program's JavaScript host, or what the program uses that no host serves.</summary>
public sealed record GeneratedHostProgram(string? Source, string? Unsupported);

public interface IHostProgramGenerator
{
    /// <summary>Generates the module with a program's imports, exports and start.</summary>
    /// <param name="request">The program.</param>
    /// <param name="helperFolder">The specifier of the hosting sources' folder, without a slash at its end.</param>
    GeneratedHostProgram Generate(JavaScriptHostRequest request, string helperFolder);
}
