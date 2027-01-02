// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>What the entry of a generated host imports besides the app's own modules.</summary>
/// <param name="HostingJavaScriptRoot">The directory of the hosting sources.</param>
/// <param name="ProgramPath">The JavaScript module generated for the program.</param>
/// <param name="FileMounts">Whether the program uses files, which JavaScript may then mount.</param>
/// <param name="Worker">Whether the host runs in a Web Worker, whose page mounts the files.</param>
/// <param name="StackTraceNames">Whether the host reads the stack traces' names, from a file the build publishes.</param>
/// <param name="TypeNames">What reads the type names the build publishes, or null when it publishes none.</param>
/// <param name="LoadsMounting">Whether the host loads the code that mounts files when it first needs it, from the file the build
/// publishes beside it. A host that is one file has it inside.</param>
internal sealed record HostProgramSource(
    string HostingJavaScriptRoot, string ProgramPath, bool FileMounts, bool Worker, bool StackTraceNames,
    TypeNameReader? TypeNames, bool LoadsMounting);
