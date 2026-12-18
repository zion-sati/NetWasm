use std::{
    collections::hash_map::RandomState,
    env,
    hash::{BuildHasher, Hasher},
    path::PathBuf,
};

use wasmtime::{Config, Engine, Error, ExternType, Linker, Module, Result, Store, ValType};

// A NetWasm plain core module in Wasmtime's core API, with no Component Model and no WASI: the
// host supplies the plugin world's one import (example:plugin/host#add) and, when the program
// seeds a hash, NetWasm's random bits (netwasm:runtime/random@1#get-random-u64), runs the module's
// initializer and calls its run export. Every import must be one of those two, under the
// Component Model's standard core names. --no-random leaves the random bits out, so a module that
// imports them fails to instantiate.
const USAGE: &str = "usage: netwasm-wasmtime-core-module-host [--no-random] <module> <input>";

fn main() -> Result<()> {
    let mut arguments = env::args().skip(1).peekable();
    let supply_random = arguments.next_if_eq("--no-random").is_none();
    let path = PathBuf::from(arguments.next().ok_or_else(|| Error::msg(USAGE))?);
    let input: i32 = arguments.next().ok_or_else(|| Error::msg(USAGE))?.parse()?;

    let mut configuration = Config::new();
    configuration.wasm_exceptions(true);
    let engine = Engine::new(&configuration)?;
    let module = Module::from_file(&engine, &path)?;

    let mut linker = Linker::new(&engine);
    for import in module.imports() {
        let world_function =
            import.module().starts_with("cm32p2|") || import.module().starts_with("cm64p2|");
        let ExternType::Func(signature) = import.ty() else {
            return Err(Error::msg(format!(
                "import {}#{} is not a function",
                import.module(),
                import.name()
            )));
        };
        let random = world_function
            && import.module().ends_with("|netwasm:runtime/random@1")
            && import.name() == "get-random-u64";
        if random {
            let returns_u64 = signature.params().len() == 0
                && signature
                    .results()
                    .map(|t| matches!(t, ValType::I64))
                    .eq([true]);
            if !returns_u64 {
                return Err(Error::msg(
                    "netwasm:runtime/random@1#get-random-u64 is not () -> i64",
                ));
            }
            if supply_random {
                // Each call is fresh random bits: RandomState's keys come from the system's entropy.
                linker.func_wrap(import.module(), import.name(), || {
                    RandomState::new().build_hasher().finish() as i64
                })?;
            }
            continue;
        }
        let add = import.module().contains("example:plugin/host") && import.name() == "add";
        let scalar = signature
            .params()
            .map(|t| matches!(t, ValType::I32))
            .eq([true, true])
            && signature
                .results()
                .map(|t| matches!(t, ValType::I32))
                .eq([true]);
        if !world_function || !add || !scalar {
            return Err(Error::msg(format!(
                "the module imports {}#{}, which is not the plugin world's add",
                import.module(),
                import.name()
            )));
        }
        linker.func_wrap(import.module(), import.name(), |left: i32, right: i32| {
            left.wrapping_add(right)
        })?;
    }

    let mut store = Store::new(&engine, ());
    let instance = linker.instantiate(&mut store, &module)?;
    let initializer = ["cm32p2_initialize", "cm64p2_initialize", "_initialize"]
        .into_iter()
        .find_map(|name| instance.get_func(&mut store, name));
    if let Some(initialize) = initializer {
        initialize.typed::<(), ()>(&store)?.call(&mut store, ())?;
    }
    let run_name = module
        .exports()
        .map(|export| export.name().to_owned())
        .find(|name| name == "run" || name.ends_with("|run"))
        .ok_or_else(|| Error::msg("the module exports no run function"))?;
    let run = instance.get_typed_func::<i32, i32>(&mut store, &run_name)?;
    println!("{}", run.call(&mut store, input)?);
    Ok(())
}
