// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli;

// The names a build's type-symbols sidecar holds (the SDK's NetWasmTypeNames). Exception names are a separate
// product decision from the rest: a host's report of an unhandled exception names its type from them even when the
// program reads no names, so ExceptionTypeNamesOnly keeps them on purpose, and only None leaves the sidecar out.
public enum TypeNameScope
{
    // Every type's and assembly's names; a program that reads a name loads them.
    Full,
    // The exception types' names, for the host's reports; the program's own names read type#<id>.
    ExceptionTypeNamesOnly,
    // No sidecar: the host's reports and the program read type#<id>.
    None,
}
