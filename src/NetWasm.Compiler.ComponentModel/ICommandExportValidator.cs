// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel;

public interface ICommandExportValidator
{
    // Rejects a world function that a command program's module does not export.
    void Validate(ComponentBuildRequest request, WitDocument document, WitWorld world);
}
