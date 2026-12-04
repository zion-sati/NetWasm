use netwasm_wasmtime_scalar_host::{WasiHostState, engine, load, wasi_linker};
use std::{env, path::PathBuf};
use wasmtime::{Error, Result, Store, error::Context};
use wasmtime_wasi::WasiCtx;

#[tokio::main(flavor = "current_thread")]
async fn main() -> Result<()> {
    let mut arguments = env::args_os().skip(1);
    let component_path =
        PathBuf::from(arguments.next().ok_or_else(|| {
            Error::msg("usage: netwasm-wasmtime-scalar-host <component> <value>")
        })?);
    let value = arguments
        .next()
        .ok_or_else(|| Error::msg("usage: netwasm-wasmtime-scalar-host <component> <value>"))?
        .to_string_lossy()
        .parse::<i32>()
        .context("value must be a signed 32-bit integer")?;
    if arguments.next().is_some() {
        return Err(Error::msg("unexpected extra argument"));
    }

    let engine = engine()?;
    let component = load(&engine, &component_path)?;
    let mut linker = wasi_linker(&engine)?;
    linker
        .root()
        .func_wrap("increment", |_store, (value,): (i32,)| Ok((value + 1,)))?;
    let mut store = Store::new(&engine, WasiHostState::new(WasiCtx::builder().build()));
    let instance = linker.instantiate_async(&mut store, &component).await?;
    let run = instance
        .get_typed_func::<(i32,), (i32,)>(&mut store, "run")
        .context("component export 'run' was not found")?;
    let (result,) = run.call_async(&mut store, (value,)).await?;
    println!("{result}");
    Ok(())
}
