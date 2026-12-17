import { readFile } from 'node:fs/promises';
import { Buffer } from 'node:buffer';
import { extname, basename, resolve } from 'node:path';
import { minify } from 'oxc-minify';
import { $init as $initBindgenComponent, generate } from '../vendor/js-component-bindgen-component.js';
import { $init as $initWasmToolsComponent, tools } from '../vendor/wasm-tools.js';
const { componentEmbed, componentNew } = tools;
import { runOptimizeComponent } from './opt.js';
import { isWindows } from './common.js';
import { ASYNC_WASI_IMPORTS, ASYNC_WASI_EXPORTS } from './constants.js';
import { generateASMJS } from './asm.js';
import { ensureWitFilesystemPreopen } from './preopens.js';
const SUPPORTED_P3_VERSIONS = ['0.3.0-rc-2026-03-15', '0.3.0'];
/**
 * Transpile a provided WebAssembly component to an ES module
 * that can be run in JS environments
 *
 * @param componentPath
 * @param [opts]
 * @returns A `Promise` that resolves to the result (generated files, etc) of the transpilation
 */
export async function transpile(componentPath, opts = {}) {
    if (opts.map && Array.isArray(opts.map)) {
        throw new Error('opts.map must be an object, not an array');
    }
    let component;
    if (opts?.stub) {
        try {
            ensureWitFilesystemPreopen();
            await $initWasmToolsComponent;
            component = componentNew(componentEmbed({
                dummy: true,
                witPath: (isWindows ? '//?/' : '') + resolve(componentPath),
            }), []);
        }
        catch (err) {
            console.error('failed to run component new:', err);
            throw err;
        }
    }
    else {
        component = await readFile(componentPath);
    }
    if (!opts?.name) {
        opts.name = basename(componentPath.slice(0, -extname(componentPath).length || Infinity));
    }
    if (opts?.asyncWasiImports) {
        opts.asyncImports = ASYNC_WASI_IMPORTS.concat(opts.asyncImports || []);
    }
    if (opts?.asyncWasiExports) {
        opts.asyncExports = ASYNC_WASI_EXPORTS.concat(opts.asyncExports || []);
    }
    return await transpileBytes(component, opts);
}
/**
 * Perform transpilation, using the transpiled js-component-bindgen Rust crate.
 *
 * @param component - component bytes
 * @param [opts] - transpilation options
 * @returns A `Promise` that resolves to the results of transpilation
 */
export async function transpileBytes(component, opts = {}) {
    await $initBindgenComponent;
    // If we specified an instantiation mode, we should disable WASI shimming
    // as the user must supply their own imports at instantiation time
    if (opts.instantiation) {
        opts.wasiShim = false;
    }
    // Perform optimization if specified
    if (opts.optimize) {
        // TODO: progress indication
        const optResult = await runOptimizeComponent(component, opts.optimizeOptions);
        component = optResult.component;
    }
    // If WASI shimming has not been explicitly disabled set up shims
    if (opts.wasiShim !== false) {
        const shims = {
            'wasi:cli/*': '@bytecodealliance/preview2-shim/cli#*',
            'wasi:clocks/*': '@bytecodealliance/preview2-shim/clocks#*',
            'wasi:filesystem/*': '@bytecodealliance/preview2-shim/filesystem#*',
            'wasi:http/*': '@bytecodealliance/preview2-shim/http#*',
            'wasi:io/*': '@bytecodealliance/preview2-shim/io#*',
            'wasi:random/*': '@bytecodealliance/preview2-shim/random#*',
            'wasi:sockets/*': '@bytecodealliance/preview2-shim/sockets#*',
        };
        // To avoid breaking compatibility with earlier version of p3 (including draft versions),
        // we over-populate the map with references to the *current* preview3-shim that has been
        // imported.
        //
        // This implicitly upgrades versions of P3 in use (a component that asks for 0.3.0 will get 0.3.1 if that
        // is the current version in preview3-shim0, but that should be acceptable as p3 should not have breaking
        // changes going forward.
        //
        for (const version of SUPPORTED_P3_VERSIONS) {
            Object.assign(shims, {
                [`wasi:cli/*@${version}`]: '@bytecodealliance/preview3-shim/cli#*',
                [`wasi:clocks/*@${version}`]: '@bytecodealliance/preview3-shim/clocks#*',
                [`wasi:filesystem/*@${version}`]: '@bytecodealliance/preview3-shim/filesystem#*',
                [`wasi:http/*@${version}`]: '@bytecodealliance/preview3-shim/http#*',
                [`wasi:random/*@${version}`]: '@bytecodealliance/preview3-shim/random#*',
                [`wasi:sockets/*@${version}`]: '@bytecodealliance/preview3-shim/sockets#*',
            });
        }
        opts.map = Object.assign(shims, opts.map || {});
    }
    // Determine the kind of instantiation that should be used (sync/async)
    let instantiation = undefined;
    if (opts.instantiation) {
        if (typeof opts.instantiation === 'string') {
            if (opts.instantiation !== 'sync' && opts.instantiation !== 'async') {
                throw new Error(`invalid/unrecognized instantiation mode [${opts.instantiation}]`);
            }
            instantiation = { tag: opts.instantiation };
        }
        else if (typeof opts.instantiation === 'object') {
            instantiation = opts.instantiation;
        }
        else {
            throw new Error('invalid instantiation configuration value');
        }
    }
    else if (opts.js) {
        // Otherwise, if `--js` is present, an `instantiate` function is required.
        instantiation = { tag: 'async' };
    }
    // Determine the async mode that should be used
    // (i.e. determining whether JSPI should be used)
    let asyncMode = undefined;
    if (opts.asyncMode === 'jspi') {
        asyncMode = {
            tag: 'jspi',
            val: {
                imports: opts.asyncImports || [],
                exports: opts.asyncExports || [],
            },
        };
    }
    // Build the options for calling into the js-component-bindgen's `generate()` export
    const generateOpts = {
        name: opts.name ?? 'component',
        map: Object.entries(opts.map ?? {}),
        instantiation,
        asyncMode,
        importBindings: opts.importBindings ? { tag: opts.importBindings } : undefined,
        validLiftingOptimization: opts.validLiftingOptimization ?? false,
        tracing: opts.tracing ?? false,
        noComponentErrorWrapping: opts.noComponentErrorWrapping ?? true,
        noNodejsCompat: opts.nodejsCompat === false,
        noTypescript: opts.emitTypescriptDeclarations === false,
        tlaCompat: opts.tlaCompat ?? false,
        base64Cutoff: opts.js ? 0 : (opts.base64Cutoff ?? 5000),
        noNamespacedExports: opts.namespacedExports === false,
        multiMemory: opts.multiMemory === true,
        bindgenEnableWasmExnref: opts.bindgenEnableWasmExnref === true,
        strict: opts.strict === true,
        perfStringsSkipCopyUtf8Validation: opts.perfStringsSkipCopyUtf8Validation === true,
        perfStringsSkipCopyUtf16Validation: opts.perfStringsSkipCopyUtf16Validation === true,
        cmRuntimeEsModule: opts.cmRuntimeEsModule,
        flagsAsBigint: opts.flagsAsBigInt === true,
        variantsInlineCases: opts.variantsInlineCases === true,
        useNamespaceObjects: opts.useNamespaceObjects === true,
        enumValuesScreamingSnakeCase: opts.enumValuesScreamingSnakeCase === true,
        idlImports: opts.experimentalIdlImports === true,
        asmjs: opts.js === true,
        // Lets hosts that forbid runtime Wasm compilation (ex. Cloudflare Workers) precompile
        // the trampolines; asm.js output converts core Wasm to JS, so it keeps them inline.
        emitConditionalSuspendingWasm: instantiation !== undefined && opts.js !== true,
    };
    // Generate the component
    const generated = generate(component, generateOpts);
    const imports = generated.imports;
    const exports = generated.exports;
    // Determine the output directory & paths
    let outDir = (opts.outDir ?? '').replace(/\\/g, '/');
    if (!outDir.endsWith('/') && outDir !== '') {
        outDir += '/';
    }
    // A core module the component holds unchanged comes back as its byte range in
    // `component` rather than a copy, which keeps a core module of any size within
    // the Component Model's limit on one list returned from a component.
    const files = generated.files.map(([name, contents]) => [
        `${outDir}${name}`,
        contents.tag === 'component-range'
            ? component.slice(Number(contents.val.offset), Number(contents.val.offset + contents.val.length))
            : contents.val,
    ]);
    // Find JS files
    const jsFile = files.find(([name]) => {
        if (typeof name !== 'string') {
            throw new Error('unexpected name value');
        }
        return name.endsWith('.js');
    });
    if (!jsFile) {
        throw new Error('failed to find generated JS module');
    }
    // Generate ASM.js from the JS files if configured
    if (opts.js && jsFile) {
        // TODO: progress report about to start (could take a while...)
        if (!instantiation) {
            throw new Error('missing required instantiation for jS');
        }
        jsFile[1] = Buffer.from(await generateASMJS({
            opts,
            inputJS: jsFile[1],
            files,
            instantiation,
            imports,
            exports,
        }));
        // TODO: stop spinner
    }
    // Perform minification if configured
    if (opts.minify && jsFile) {
        const minified = await minify('component.js', Buffer.from(jsFile[1]).toString('utf8'), {
            module: true,
            compress: {
                target: 'es2019',
            },
            mangle: {
                keepNames: true,
            },
        });
        if (minified.errors.length) {
            throw new Error(`Failed to minify generated JavaScript: ${minified.errors.map((error) => error.message).join('\n')}`);
        }
        jsFile[1] = new TextEncoder().encode(minified.code);
    }
    return { files: Object.fromEntries(files), imports, exports };
}
//# sourceMappingURL=transpile.js.map