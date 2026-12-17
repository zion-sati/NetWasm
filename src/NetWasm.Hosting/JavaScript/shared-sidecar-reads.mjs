// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// One startup's reads of its symbols sidecars (issue 390). Two consumers need each file: the loader, which keeps the
// type names for the host's reports of unhandled exceptions, and the sidecar mount, which hands the files to the
// program. Which of them runs first depends on the host path, so both read through these shared reads: the first
// read of a file goes to the transport, and the other consumer gets a copy of the same bytes. Each consumer still
// verifies its copy. A failed read is shared too, so a file the deployment lists but does not serve is requested once,
// and each consumer goes on without it as it would after any failed read; a later startup reads again. The consumers
// of one startup share its cancellation signal.
const sharedRoles = new Set(["type-symbols", "method-symbols"]);

export function createSharedSidecarReads() {
  const reads = new Map();
  return Object.freeze({
    wrap(readArtifact) {
      if (typeof readArtifact !== "function") {
        throw new TypeError("shared sidecar reads need an artifact reader");
      }
      return async function readSharedArtifact(artifact, signal) {
        if (!sharedRoles.has(artifact?.role)) {
          return readArtifact(artifact, signal);
        }
        const key = `${artifact.relativePath}\n${artifact.sha256}`;
        let read = reads.get(key);
        if (read === undefined) {
          read = Promise.resolve().then(() => readArtifact(artifact, signal));
          reads.set(key, read);
        }
        const bytes = await read;
        return bytes instanceof Uint8Array ? new Uint8Array(bytes) : bytes;
      };
    },
  });
}

// The reader a loader or mount uses: the shared one when the startup supplies shared reads.
export function shareSidecarReads(sharedReads, readArtifact) {
  if (sharedReads === undefined || sharedReads === null) {
    return readArtifact;
  }
  if (typeof sharedReads !== "object" || typeof sharedReads.wrap !== "function") {
    throw new TypeError("shared sidecar reads are invalid");
  }
  return sharedReads.wrap(readArtifact);
}
