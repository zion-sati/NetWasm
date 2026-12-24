// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline;

internal interface ICompilationOptionsFingerprinter
{
    /// <summary>
    /// Everything of a compile's options that shapes its output, as one fingerprint: two compiles
    /// with the same fingerprint and the same inputs make the same module. Output and
    /// intermediate paths, logging, metrics and unit switches are left out; the WIT file is taken
    /// by its content.
    /// </summary>
    string Fingerprint(CompilerOptions options);
}
