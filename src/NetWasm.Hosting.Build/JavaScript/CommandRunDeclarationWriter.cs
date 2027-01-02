// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal sealed class CommandRunDeclarationWriter : ICommandRunDeclarationWriter
{
    private const string Run = """
        export interface NetWasmRunOptions {
          arguments?: readonly string[];
          environment?: Record<string, string>;
          signal?: AbortSignal | null;
          stderr?: (line: string) => void;
          stdout?: (line: string) => void;
        }
        export interface NetWasmExecutionFailure {
          readonly phase: "validation" | "instantiation" | "execution" | "observation" | "cleanup" | "output";
          readonly code: string;
          readonly message: string;
          readonly detail?: string;
        }
        export interface NetWasmExecutionResult {
          readonly schemaVersion: 1;
          readonly completionKind: "normal" | "managedFailure" | "managedCancellation" | "callerCancellation" | "contractFailure" | "hostFailure";
          readonly exitCode: number | null;
          readonly primaryFailure: NetWasmExecutionFailure | null;
          readonly cleanupFailures: readonly NetWasmExecutionFailure[];
        }
        export declare function run(options?: NetWasmRunOptions): Promise<NetWasmExecutionResult>;

        """;

    private const string FileMounts = """
        /** What the user picked: a File or Blob mounts read-only; a handle mounts read-write. */
        export type NetWasmMountSource = Blob | FileSystemFileHandle | FileSystemDirectoryHandle;
        /** Mounts a picked file or directory at an absolute path the program's File APIs see. */
        export declare function mount(guestPath: string, source: NetWasmMountSource): Promise<void>;
        export declare function unmount(guestPath: string): void;
        /** Writes a handle mount's changes back to what the user picked. */
        export declare function sync(guestPath: string): Promise<void>;

        """;

    public string Write(bool fileMounts) => fileMounts ? Run + FileMounts : Run;
}
