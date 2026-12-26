// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Browser;

/// <summary>A linked raw module and the JavaScript host written for it.</summary>
/// <param name="Module">The module, with the id its host checks. Give <c>createHost()</c> this one.</param>
/// <param name="Source">
/// A JavaScript module that exports <c>createHost(module, options)</c>, as the published host of an app that loads its
/// own files does. An app that uses files gets <c>mount</c>, <c>unmount</c> and <c>sync</c> from it too.
/// </param>
public sealed record BrowserHostProgram(byte[] Module, string Source);
