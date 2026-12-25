//! FRD Upgraded libdeflate whole-buffer ZLIB & raw DEFLATE decompression (libdeflate 1.27, MIT).
//! Exposes both Adler-32-verified ZLIB (`zlib` / `zlib_uninit`) and headerless raw DEFLATE
//! (`deflate` / `deflate_uninit`) plus zero-allocation thread-local fast helpers (`zlib_tls` / `deflate_tls`).

use std::cell::RefCell;
use std::ffi::c_void;
use std::mem::MaybeUninit;

unsafe extern "C" {
    fn libdeflate_alloc_decompressor() -> *mut c_void;
    fn libdeflate_free_decompressor(d: *mut c_void);
    fn libdeflate_deflate_decompress_ex(
        d: *mut c_void,
        input: *const c_void,
        in_nbytes: usize,
        out: *mut c_void,
        out_nbytes_avail: usize,
        actual_in_nbytes_ret: *mut usize,
        actual_out_nbytes_ret: *mut usize,
    ) -> i32;
    fn libdeflate_zlib_decompress_ex(
        d: *mut c_void,
        input: *const c_void,
        in_nbytes: usize,
        out: *mut c_void,
        out_nbytes_avail: usize,
        actual_in_nbytes_ret: *mut usize,
        actual_out_nbytes_ret: *mut usize,
    ) -> i32;
}

/// Result code from `libdeflate_result`: 1 bad data, 2 short output, 3 insufficient space, -1 OOM.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Error(pub i32);

/// A reusable per-thread decompressor instance.
pub struct Decompressor(*mut c_void);

thread_local! {
    static TLS_DECOMPRESSOR: RefCell<Option<Decompressor>> = const { RefCell::new(None) };
}

impl Decompressor {
    pub fn new() -> Option<Decompressor> {
        // SAFETY: allocates a standalone libdeflate decompressor state; returns null on OOM.
        let d = unsafe { libdeflate_alloc_decompressor() };
        (!d.is_null()).then_some(Decompressor(d))
    }

    /// Decompresses a ZLIB stream (with Adler-32 verification) into `out`, returning bytes written.
    pub fn zlib(&mut self, input: &[u8], out: &mut [u8]) -> Result<usize, Error> {
        // SAFETY: MaybeUninit<u8> has identical layout to u8 and decoder only writes output bytes.
        let out = unsafe { std::slice::from_raw_parts_mut(out.as_mut_ptr().cast(), out.len()) };
        self.zlib_uninit(input, out)
    }

    /// Decompresses a ZLIB stream directly into uninitialized destination memory.
    pub fn zlib_uninit(&mut self, input: &[u8], out: &mut [MaybeUninit<u8>]) -> Result<usize, Error> {
        let (mut used, mut written) = (0usize, 0usize);
        // SAFETY: valid decompressor pointer, readable input slice, exclusive writable output slice.
        let r = unsafe {
            libdeflate_zlib_decompress_ex(
                self.0,
                input.as_ptr().cast(),
                input.len(),
                out.as_mut_ptr().cast(),
                out.len(),
                &mut used,
                &mut written,
            )
        };
        if r == 0 { Ok(written) } else { Err(Error(r)) }
    }

    /// Decompresses a raw headerless DEFLATE stream into `out` (used by raw container chunks).
    pub fn deflate(&mut self, input: &[u8], out: &mut [u8]) -> Result<usize, Error> {
        // SAFETY: MaybeUninit<u8> has identical layout to u8 and decoder only writes output bytes.
        let out = unsafe { std::slice::from_raw_parts_mut(out.as_mut_ptr().cast(), out.len()) };
        self.deflate_uninit(input, out)
    }

    /// Decompresses a raw headerless DEFLATE stream directly into uninitialized destination memory.
    pub fn deflate_uninit(&mut self, input: &[u8], out: &mut [MaybeUninit<u8>]) -> Result<usize, Error> {
        let (mut used, mut written) = (0usize, 0usize);
        // SAFETY: valid decompressor pointer, readable input slice, exclusive writable output slice.
        let r = unsafe {
            libdeflate_deflate_decompress_ex(
                self.0,
                input.as_ptr().cast(),
                input.len(),
                out.as_mut_ptr().cast(),
                out.len(),
                &mut used,
                &mut written,
            )
        };
        if r == 0 { Ok(written) } else { Err(Error(r)) }
    }
}

/// Zero-allocation thread-local ZLIB decompression helper.
pub fn zlib_tls(input: &[u8], out: &mut [u8]) -> Result<usize, Error> {
    TLS_DECOMPRESSOR.with(|cell| {
        let mut slot = cell.borrow_mut();
        if slot.is_none() {
            *slot = Decompressor::new();
        }
        slot.as_mut().ok_or(Error(-1))?.zlib(input, out)
    })
}

/// Zero-allocation thread-local raw DEFLATE decompression helper.
pub fn deflate_tls(input: &[u8], out: &mut [u8]) -> Result<usize, Error> {
    TLS_DECOMPRESSOR.with(|cell| {
        let mut slot = cell.borrow_mut();
        if slot.is_none() {
            *slot = Decompressor::new();
        }
        slot.as_mut().ok_or(Error(-1))?.deflate(input, out)
    })
}

impl Drop for Decompressor {
    fn drop(&mut self) {
        // SAFETY: frees the decompressor owned exclusively by self.
        unsafe { libdeflate_free_decompressor(self.0) };
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    const HELLO: [u8; 19] = [
        0x78, 0x9c, 0xcb, 0x48, 0xcd, 0xc9, 0xc9, 0x57, 0xc8, 0x40, 0x27, 0x01, 0x68, 0x03, 0x08,
        0xb1, 0x00, 0x00, 0x00,
    ];

    #[test]
    fn zlib_and_raw_deflate_and_tls_helpers_match() {
        let expected = b"hello hello hello hello";
        let mut out = [0u8; 32];
        let n = zlib_tls(&HELLO, &mut out).unwrap();
        assert_eq!(&out[..n], expected);

        // Strip 2-byte zlib header (0x78, 0x9c) and 4-byte Adler-32 trailer to test raw DEFLATE:
        let raw_deflate = &HELLO[2..12];
        let mut raw_out = [0u8; 32];
        let rn = deflate_tls(raw_deflate, &mut raw_out).unwrap();
        assert_eq!(&raw_out[..rn], expected);
    }
}
