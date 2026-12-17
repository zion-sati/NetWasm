# Jco 1.41.0 NetWasm patch

This patch changes Jco's generated JavaScript and its transpile API. It exposes
`_util.isComponentError`, a predicate for genuine declared-result errors that
uses module-private identity rather than trusting error properties (proposed
upstream in bytecodealliance/jco#2425). It also completes a stream read with
the values the host already supplied: Jco's host injection drained them into
the read and then waited on an asynchronous source for more, so a read whose
buffered values were fewer than its size waited until the source produced
again, and a read cancelled meanwhile stranded them (reported upstream in
bytecodealliance/jco#2435). And it resumes a guest that yielded on the next macrotask
(`setImmediate`, else a `MessageChannel`) instead of `setTimeout`, whose minimum delay
(1 ms in Node.js, 4 ms in browsers once timers nest) a guest that yields after every
console write paid on every write. Last, a host read or write of a stream or future that the
other end has yet to complete waits for its event instead of polling with `setInterval`:
a guest resumed on the next macrotask runs before such a timer fires, so a guest that
wrote a line and then computed without waiting lost the line. And it releases what finished streams, futures and calls hold. Nothing removed a
stream or future from its global map, or a copy's buffer from the buffer manager; a
host-fed stream's writer, and a stream or future the guest handed the host, stayed in the
component's tables after their reader was done; and an async import's results were lowered
twice, so an owned resource it returned was registered twice and a string or list was
allocated twice. A stream or future now leaves its map once both ends are dropped, a
host-fed one with its host-held writer once its reader is dropped, and one the host reads
once the host drops it or, for a future, once its read completes; a copy's buffer leaves
when its completion event is produced; and the generated call leaves an async import's
handles, strings and lists to the subtask's lowering, as it already did for futures and
streams. And it wakes the scheduler, rather than polling every 10 ms, when an
event becomes pending, a subtask resolves or backpressure changes, so a guest
waiting on the host resumes as soon as the host is done; and it carries a
stream<u8>'s bytes as Uint8Arrays copied in bulk rather than as JavaScript
arrays filled one byte at a time. The generated code reads `JCO_DEBUG` inside a
`try`, so a host that refuses the read, such as Deno with a scoped `--allow-env`,
still loads the bindings. Last, the bindgen returns a core module the component
holds unchanged as its byte range in the component rather than a copy, and
jco-transpile's `transpileBytes` takes the bytes from the component: one list
returned from a component holds at most 2^28 - 1 bytes, so a core module of
256 MiB or more could not be transpiled (reported upstream in
bytecodealliance/jco#2642). Because the module's results and the code that reads
them change together, three files are replaced, all built from the same source:
the bindgen module, its generated bindings and jco-transpile's compiled
`dist/transpile.js`. The patch is based on Jco tag `jco-v1.41.0` at commit
`04fe1e247df7c53a09ac047b30f24fa2386aa7c8`.

The authoritative build recipe lives in `NetWasm.NativeTools` at commit
`fc2b19f16f8499361f2843af0b30f16d450d2031`. It pins the upstream source,
patch, tool versions and release identity, applies deterministic Rust path
remapping, runs the bindgen crate's tests, exercises the built files against a
declared-error component, a refused `JCO_DEBUG` read and a core module returned as
a range of the component, and rejects build-machine paths before packaging.

To reproduce the checked-in replacements:

1. Check out the exact `NetWasm.NativeTools` builder commit recorded above.
2. Run its pinned builder:

   ```sh
   python3 eng/build-jco-bindgen.py \
     --output-dir /tmp/jco-bindgen-outputs \
     --receipt /tmp/jco-build-receipt.json \
     --cache /tmp/jco-build-cache
   ```

3. Run `eng/package-jco-bindgen-release.py` there to validate the receipt and
   deterministic archive.
4. Copy the three validated files here and verify every SHA-256 digest in
   `patch-manifest.json`.

Keep changes to the Jco build procedure in `NetWasm.NativeTools`; this directory
retains the consumed files, reviewable source patch, license and pinned
provenance only. The path remapping is part of the artifact contract because
unmapped Rust panic locations expose the producing machine's build paths.

The staging script verifies the original upstream artifacts, the source patch,
the upstream license and the rebuilt replacements before publishing a toolchain
asset generation.
