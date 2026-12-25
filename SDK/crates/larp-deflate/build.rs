//! FRD Upgraded libdeflate decompression builder (based on libdeflate 1.27, Eric Biggers, MIT).
//! Adds aggressive -O3 / /O2+AVX2 / Zen 5 AVX-512 vectorization flags when targeting modern x86-64 CPUs
//! (such as AMD Ryzen 7 9800X3D) while keeping runtime CPU feature dispatch safe on fallback hosts.

use std::path::PathBuf;

fn main() {
    let root = std::env::var_os("LARP_DEFLATE_SRC").map(PathBuf::from).unwrap_or_else(|| {
        std::path::Path::new(env!("CARGO_MANIFEST_DIR"))
            .join("..")
            .join("..")
            .join("third-party")
            .join("libdeflate-1.27")
    });
    println!("cargo:rerun-if-env-changed=LARP_DEFLATE_SRC");
    println!("cargo:rerun-if-env-changed=FRD_ZEN5_AVX512");
    println!("cargo:rerun-if-changed={}", root.display());
    if !root.join("libdeflate.h").exists() {
        panic!("libdeflate: no sources at {} (set LARP_DEFLATE_SRC)", root.display());
    }

    let lib = root.join("lib");
    let target_arch = std::env::var("CARGO_CFG_TARGET_ARCH").unwrap_or_default();
    let target_env = std::env::var("CARGO_CFG_TARGET_ENV").unwrap_or_default();
    let target_features = std::env::var("CARGO_CFG_TARGET_FEATURE").unwrap_or_default();
    let zen5_avx512 = std::env::var("FRD_ZEN5_AVX512").as_deref() == Ok("1")
        || target_features.split(',').any(|f| f == "avx512f");
    let has_avx2 = zen5_avx512 || target_features.split(',').any(|f| f == "avx2");

    let mut build = cc::Build::new();
    build
        .include(&root)
        .std("c11")
        .files([
            lib.join("utils.c"),
            lib.join("x86").join("cpu_features.c"),
            lib.join("arm").join("cpu_features.c"),
            lib.join("deflate_decompress.c"),
            lib.join("zlib_decompress.c"),
            lib.join("adler32.c"),
        ])
        .warnings(false)
        .opt_level(3);

    if target_arch == "x86_64" {
        if target_env == "msvc" {
            if zen5_avx512 {
                build.flag_if_supported("/arch:AVX512");
            } else if has_avx2 {
                build.flag_if_supported("/arch:AVX2");
            }
        } else if zen5_avx512 {
            build.flag_if_supported("-march=znver5");
        } else if has_avx2 {
            build.flag_if_supported("-mavx2").flag_if_supported("-mbmi2");
        }
    }

    build.compile("larp_deflate");
}
