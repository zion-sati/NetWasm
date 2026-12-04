use netwasm_wasmtime_scalar_host::{WasiHostState, engine, load, wasi_linker};
use std::{env, path::PathBuf};
use wasmtime::{Error, Result, Store, error::Context};
use wasmtime_wasi::WasiCtx;

#[tokio::main(flavor = "current_thread")]
async fn main() -> Result<()> {
    let mut arguments = env::args_os().skip(1);
    let component_path =
        PathBuf::from(arguments.next().ok_or_else(|| {
            Error::msg("usage: netwasm-wasmtime-string-host <component> <value>")
        })?);
    let value = arguments
        .next()
        .ok_or_else(|| Error::msg("usage: netwasm-wasmtime-string-host <component> <value>"))?
        .to_string_lossy()
        .into_owned();
    if arguments.next().is_some() {
        return Err(Error::msg("unexpected extra argument"));
    }

    let engine = engine()?;
    let component = load(&engine, &component_path)?;
    let mut linker = wasi_linker(&engine)?;
    linker
        .root()
        .func_wrap("echo", |_store, (value,): (String,)| Ok((value,)))?;
    let mut store = Store::new(&engine, WasiHostState::new(WasiCtx::builder().build()));
    let instance = linker.instantiate_async(&mut store, &component).await?;
    let echo_back = instance
        .get_typed_func::<(String,), (String,)>(&mut store, "echo-back")
        .context("component export 'echo-back' was not found")?;
    let (result,) = echo_back.call_async(&mut store, (value.clone(),)).await?;
    if result != value {
        return Err(Error::msg("initial string round trip changed its value"));
    }
    // TypedFunc::call_async performs canonical post-return before it returns.
    // Repeated calls exercise cleanup and reuse of the same instance.
    let boundaries = [
        String::new(),
        "nul\0tail Ω 😀".to_owned(),
        "x".repeat(32767),
        "x".repeat(32768),
        "x".repeat(32769),
        "Ω😀\0".repeat(65537),
        "after-large".to_owned(),
    ];
    for _ in 0..2 {
        for expected in &boundaries {
            let (observed,) = echo_back.call_async(&mut store, (expected.clone(),)).await?;
            if &observed != expected {
                return Err(Error::msg(
                    "repeated boundary string round trip changed its value",
                ));
            }
        }
    }
    println!("{result}");
    Ok(())
}
